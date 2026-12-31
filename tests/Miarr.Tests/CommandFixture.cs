using System.Net.Http.Json;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

/// <summary>Plays the other side of a chat for one connected bot.</summary>
public abstract class CommandFixture : IAsyncDisposable
{
    protected const long Admin = 555;
    protected const long Group = 3001;

    protected ApiFactory Factory { get; } = new();

    protected HttpClient Client { get; }

    protected CommandFixture() => Client = Factory.CreateApiClient();

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    protected async Task<long> PersonaIdAsync(string name)
    {
        var personas = await Client.GetFromJsonAsync<PersonaDto[]>("/api/personas", Token);
        return personas!.Single(p => p.Name == name).Id;
    }

    /// <summary>Receives a message and returns the texts and stickers the bot sent because of it.</summary>
    protected async Task<SentDto[]> ReceiveAsync(long botId, string text, long sender = Admin)
    {
        var before = await SentAsync(botId);
        await Client.PostAsJsonAsync($"/api/dev/bots/{botId}/incoming", new DevIncomingInput(Group, sender, text), Token);
        return (await SentAsync(botId))[before.Length..];
    }

    private async Task<SentDto[]> SentAsync(long botId) =>
        (await Client.GetFromJsonAsync<SentDto[]>($"/api/dev/bots/{botId}/sent", Token))!;
}
