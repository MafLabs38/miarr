using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class ChatViewApiTests : IDisposable
{
    private const long Group = 3001;

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ChatViewApiTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<MessageDto[]> MessagesAsync(long botId) =>
        (await _client.GetFromJsonAsync<MessageDto[]>($"/api/bots/{botId}/chats/{Group}/messages", Token))!;

    [Fact]
    public async Task The_chat_shows_everyone_in_order_stickers_included()
    {
        var mia = await ConnectedBot.CreateAsync(_client, "+33600000001");
        var jules = await ConnectedBot.CreateAsync(_client, "+33600000002");
        await _client.PostAsJsonAsync($"/api/dev/bots/{mia.Id}/incoming", new DevIncomingInput(Group, 42, "Salut"), Token);
        await _client.PostAsJsonAsync($"/api/bots/{jules.Id}/send", new SendTextInput(Group, "Yo"), Token);
        await _client.PostAsJsonAsync($"/api/bots/{mia.Id}/sticker", new SendStickerInput(Group), Token);

        var messages = await MessagesAsync(mia.Id);

        messages.Select(m => m.Text).Should().Equal("Salut", "Yo", "");
        messages.Select(m => m.Media).Should().Equal("none", "none", "other");
        messages.Select(m => m.SenderId).Should().Equal(42, 1000 + jules.Id, 1000 + mia.Id);
    }

    [Fact]
    public async Task A_bot_that_is_not_connected_shows_nothing()
    {
        var mia = await ConnectedBot.CreateAsync(_client);
        await _client.PostAsync($"/api/bots/{mia.Id}/disconnect", null, Token);

        var response = await _client.GetAsync($"/api/bots/{mia.Id}/chats/{Group}/messages", Token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("chats/3001/messages/1/media")]
    [InlineData("peers/42/photo")]
    public async Task A_missing_image_is_not_found(string path)
    {
        var mia = await ConnectedBot.CreateAsync(_client);

        var response = await _client.GetAsync($"/api/bots/{mia.Id}/{path}", Token);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
