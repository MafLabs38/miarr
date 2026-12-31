namespace Miarr.Llm;

/// <summary>Role is "system", "user" or "assistant".</summary>
public sealed record ChatTurn(string Role, string Content);

public interface IChatCompleter
{
    /// <summary>Returns the reply text. Throws LlmException on any failure: an error text must never reach Telegram.</summary>
    Task<string> CompleteAsync(string model, double temperature, int maxTokens, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken);
}

public sealed class LlmException(string message, Exception? inner = null) : Exception(message, inner);
