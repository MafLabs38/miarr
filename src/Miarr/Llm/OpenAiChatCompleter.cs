using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Miarr.Llm;

/// <summary>Any server that speaks the OpenAI chat completions protocol. The key never appears in an error message.</summary>
public sealed class OpenAiChatCompleter(HttpClient http, IOptions<MiarrOptions> options) : IChatCompleter
{
    public async Task<string> CompleteAsync(string model, double temperature, int maxTokens, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken)
    {
        var settings = options.Value.Llm;
        var key = await ReadKeyAsync(settings, cancellationToken);
        if (key.Length == 0 && settings.BaseUrl == new LlmOptions().BaseUrl)
        {
            throw new LlmException("Clé LLM non configurée");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, settings.BaseUrl.TrimEnd('/') + "/chat/completions")
            {
                Content = JsonContent.Create(new Request(model, turns, temperature, maxTokens)),
            };
            if (key.Length > 0)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            }

            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new LlmException($"Le service LLM a répondu {(int)response.StatusCode}");
            }

            var body = await response.Content.ReadFromJsonAsync<Response>(cancellationToken);
            var reply = body?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
            return string.IsNullOrEmpty(reply) ? throw new LlmException("Réponse vide du service LLM") : reply;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new LlmException("Service LLM injoignable", ex);
        }
    }

    private static async Task<string> ReadKeyAsync(LlmOptions settings, CancellationToken cancellationToken)
    {
        if (settings.ApiKey.Length > 0 || settings.ApiKeyFile.Length == 0)
        {
            return settings.ApiKey;
        }

        try
        {
            return (await File.ReadAllTextAsync(settings.ApiKeyFile, cancellationToken)).Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new LlmException("Fichier de clé LLM illisible", ex);
        }
    }

    private sealed record Request(string Model, IReadOnlyList<ChatTurn> Messages, double Temperature, [property: JsonPropertyName("max_tokens")] int MaxTokens);

    private sealed record Response(Choice[]? Choices);

    private sealed record Choice(Message? Message);

    private sealed record Message(string? Content);
}
