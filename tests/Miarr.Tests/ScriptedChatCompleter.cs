using Miarr.Llm;

namespace Miarr.Tests;

/// <summary>Gives the replies it was handed, in order; the last one again once they are all said.</summary>
public sealed class ScriptedChatCompleter(params string[] replies) : IChatCompleter
{
    private int _calls;

    public int Calls => _calls;

    public Task<string> CompleteAsync(string model, double temperature, int maxTokens, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken) =>
        Task.FromResult(replies[Math.Min(_calls++, replies.Length - 1)]);
}
