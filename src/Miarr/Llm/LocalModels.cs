using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Miarr.Llm;

/// <summary>State: "loaded", "loading", "sleeping" (memory freed, woken by the next request) or "unloaded".</summary>
public sealed record LocalModel(string Id, string State);

/// <summary>The models of a llama.cpp server started in router mode: list, start, stop.</summary>
public sealed class LocalModels(HttpClient http, IOptions<MiarrOptions> options)
{
    private string Root => options.Value.Llm.ManagementUrl.TrimEnd('/');

    /// <summary>False when no local server is configured.</summary>
    public bool Managed => Root.Length > 0;

    public async Task<IReadOnlyList<LocalModel>> ListAsync(CancellationToken cancellationToken)
    {
        if (!Managed)
        {
            return [];
        }

        var body = await CallAsync(() => http.GetFromJsonAsync<Listing>(Root + "/models", cancellationToken));
        return body?.Data?.Select(m => new LocalModel(m.Id, m.Status?.Value ?? "unloaded")).OrderBy(m => m.Id, StringComparer.Ordinal).ToList() ?? [];
    }

    public Task LoadAsync(string id, CancellationToken cancellationToken) => PostAsync("/models/load", id, cancellationToken);

    public Task UnloadAsync(string id, CancellationToken cancellationToken) => PostAsync("/models/unload", id, cancellationToken);

    /// <summary>The model of the persona, else the local model that is started, else the default of the settings.</summary>
    public async Task<string> ResolveAsync(string personaModel, CancellationToken cancellationToken)
    {
        if (personaModel.Length > 0)
        {
            return personaModel;
        }

        if (!Managed)
        {
            return options.Value.Llm.DefaultModel;
        }

        var models = await ListAsync(cancellationToken);
        return models.FirstOrDefault(m => m.State != "unloaded")?.Id
            ?? throw new LlmException("Aucun modèle local démarré (page Modèle)");
    }

    private Task<bool> PostAsync(string path, string id, CancellationToken cancellationToken) => CallAsync(async () =>
    {
        using var response = await http.PostAsJsonAsync(Root + path, new { model = id }, cancellationToken);
        return response.IsSuccessStatusCode ? true : throw new LlmException($"Le serveur de modèles a répondu {(int)response.StatusCode}");
    });

    private static async Task<T> CallAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new LlmException("Serveur de modèles injoignable", ex);
        }
    }

    private sealed record Listing(Entry[]? Data);

    private sealed record Entry(string Id, Status? Status);

    private sealed record Status(string? Value);
}
