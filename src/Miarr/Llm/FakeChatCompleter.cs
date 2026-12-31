namespace Miarr.Llm;

/// <summary>Llm:BaseUrl = "fake": no network, a predictable reply.</summary>
public sealed class FakeChatCompleter : IChatCompleter
{
    public Task<string> CompleteAsync(string model, double temperature, int maxTokens, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken) =>
        Task.FromResult("Réponse simulée à : " + turns.Last(t => t.Role == "user").Content);
}
