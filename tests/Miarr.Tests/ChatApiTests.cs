using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class ChatApiTests : IAsyncDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ChatApiTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private Task<HttpResponseMessage> SendAsync(long botId, long chatId, string text) =>
        _client.PostAsJsonAsync($"/api/bots/{botId}/send", new SendTextInput(chatId, text), Token);

    private async Task<SentDto[]> SentAsync(long botId) =>
        (await _client.GetFromJsonAsync<SentDto[]>($"/api/dev/bots/{botId}/sent", Token))!;

    [Fact]
    public async Task Chats_are_sorted_by_title()
    {
        var bot = await ConnectedBot.CreateAsync(_client);

        var chats = await _client.GetFromJsonAsync<ChatDto[]>($"/api/bots/{bot.Id}/chats", Token);

        chats!.Select(chat => chat.Title).Should().Equal("Alice", "Canal de test", "Groupe de test");
    }

    [Fact]
    public async Task A_text_and_a_sticker_are_sent_and_logged()
    {
        var bot = await ConnectedBot.CreateAsync(_client);

        (await SendAsync(bot.Id, 3001, "/ping")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var sticker = await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/sticker", new SendStickerInput(3001), Token);
        sticker.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var sent = await SentAsync(bot.Id);
        sent.Should().Equal(new SentDto(3001, "ping", false), new SentDto(3001, "", true));
        var activity = await _client.GetFromJsonAsync<ActivityDto[]>($"/api/activity?botId={bot.Id}", Token);
        activity!.Select(a => a.Kind).Should().Contain(["send", "sticker", "connect"]);
    }

    [Fact]
    public async Task An_empty_or_too_long_text_is_refused()
    {
        var bot = await ConnectedBot.CreateAsync(_client);

        (await SendAsync(bot.Id, 3001, "  ")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(bot.Id, 3001, new string('a', 4097))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_unknown_bot_is_not_found_and_a_stopped_one_is_a_conflict()
    {
        var input = new BotInput("Bot", "+33600000002", 1, "0123456789abcdef0123456789abcdef", null, "/", [], false);
        var created = await _client.PostAsJsonAsync("/api/bots", input, Token);
        var bot = (await created.Content.ReadFromJsonAsync<BotDto>(Token))!;

        (await SendAsync(999, 3001, "x")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(bot.Id, 3001, "x")).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task The_twenty_first_send_of_a_minute_is_refused()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        for (var i = 0; i < 20; i++)
        {
            (await SendAsync(bot.Id, 3001, "x")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        (await SendAsync(bot.Id, 3001, "x")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task A_telegram_error_is_a_bad_gateway()
    {
        var bot = await ConnectedBot.CreateAsync(_client);

        (await SendAsync(bot.Id, 1, "x")).StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task The_simulation_routes_do_not_exist_with_the_real_telegram()
    {
        await using var real = _factory.WithWebHostBuilder(b => b.UseSetting("Telegram:Mode", "Real"));

        var response = await real.CreateClient().GetAsync("/api/dev/bots/1/sent", Token);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
