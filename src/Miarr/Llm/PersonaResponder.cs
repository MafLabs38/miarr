using Miarr.Data;

namespace Miarr.Llm;

/// <summary>A persona answers one message.</summary>
public sealed class PersonaResponder(IChatCompleter completer, LocalModels models)
{
    public Task<string> ReplyAsync(Persona persona, string userText, CancellationToken cancellationToken)
    {
        ChatTurn[] turns = [new("system", persona.SystemPrompt), new("user", userText)];
        return CompleteAsync(persona, persona.MaxTokens, turns, cancellationToken);
    }

    public async Task<string> CompleteAsync(Persona persona, int maxTokens, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken)
    {
        var model = await models.ResolveAsync(persona.Model, cancellationToken);
        return ReplyText.Plain(await completer.CompleteAsync(model, persona.Temperature, maxTokens, turns, cancellationToken));
    }
}
