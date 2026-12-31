using System.Net.Http.Json;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

/// <summary>A bot created and logged in on the simulated Telegram.</summary>
public static class ConnectedBot
{
    public static async Task<BotDto> CreateAsync(HttpClient client, string phone = "+33600000001", long? personaId = null)
    {
        var token = TestContext.Current.CancellationToken;
        var input = new BotInput("Bot connecté", phone, 1, "0123456789abcdef0123456789abcdef", personaId, "/", [555], false);
        var created = await client.PostAsJsonAsync("/api/bots", input, token);
        var bot = (await created.Content.ReadFromJsonAsync<BotDto>(token))!;
        await client.PostAsync($"/api/bots/{bot.Id}/connect", null, token);
        await client.PostAsJsonAsync($"/api/bots/{bot.Id}/login", new LoginInput("12345"), token);
        return bot;
    }
}
