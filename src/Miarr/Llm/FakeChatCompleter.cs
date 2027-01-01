using System.Security.Cryptography;
using System.Text;

namespace Miarr.Llm;

/// <summary>Llm:BaseUrl = "fake": no network, a predictable reply.</summary>
public sealed class FakeChatCompleter : IChatCompleter
{
    private const string Quoting = "Réponse simulée à : ";

    public Task<string> CompleteAsync(string model, double temperature, int maxTokens, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken)
    {
        var said = turns.Last(t => t.Role == "user").Content;

        // Quotes inside quotes are the very loop the aquarium drops: past two, a number stands for the message.
        var reply = said.Split(Quoting).Length > 2
            ? "Réponse simulée n° " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(said)))[..8]
            : Quoting + said;
        return Task.FromResult(reply);
    }
}
