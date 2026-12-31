using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class AccountViewApiTests : IDisposable
{
    private const long Group = 3001;

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public AccountViewApiTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task The_chat_with_the_latest_message_comes_first_with_its_preview()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/send", new SendTextInput(Group, "Dernier mot"), Token);

        var chats = await _client.GetFromJsonAsync<ChatDto[]>($"/api/bots/{bot.Id}/chats", Token);

        chats![0].Id.Should().Be(Group);
        chats[0].Preview.Should().Be("Dernier mot");
        chats[0].LastAt.Should().NotBeNull();
    }

    [Fact]
    public async Task A_chosen_sticker_is_sent()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        var packs = await _client.GetFromJsonAsync<StickerPackDto[]>($"/api/bots/{bot.Id}/sticker-packs", Token);
        var stickers = await _client.GetFromJsonAsync<StickerDto[]>($"/api/bots/{bot.Id}/sticker-packs/{packs![0].Id}", Token);

        var response = await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/sticker", new SendStickerInput(Group, stickers![1].Id), Token);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var messages = await _client.GetFromJsonAsync<MessageDto[]>($"/api/bots/{bot.Id}/chats/{Group}/messages", Token);
        messages!.Select(m => m.Label).Should().Equal("🔥");
    }

    [Fact]
    public async Task An_unreadable_sticker_id_is_refused()
    {
        var bot = await ConnectedBot.CreateAsync(_client);

        var response = await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/sticker", new SendStickerInput(Group, "abc"), Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Checking_the_sessions_creates_the_backup_and_dates_both()
    {
        var bot = await ConnectedBot.CreateAsync(_client);

        var response = await _client.PostAsync($"/api/bots/{bot.Id}/sessions/check", null, Token);

        var sessions = await response.Content.ReadFromJsonAsync<SessionsDto>(Token);
        sessions!.HasBackup.Should().BeTrue();
        sessions.CheckedAt.Should().NotBeNull();
        sessions.BackupCheckedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Turning_the_backup_off_removes_it_and_none_is_created_again()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        await _client.PostAsync($"/api/bots/{bot.Id}/sessions/check", null, Token);
        var input = new BotInput(bot.Name, bot.PhoneNumber, bot.ApiId, "", null, "/", [555], false, KeepBackup: false);

        await _client.PutAsJsonAsync($"/api/bots/{bot.Id}", input, Token);
        var response = await _client.PostAsync($"/api/bots/{bot.Id}/sessions/check", null, Token);

        var sessions = await response.Content.ReadFromJsonAsync<SessionsDto>(Token);
        sessions!.KeepBackup.Should().BeFalse();
        sessions.HasBackup.Should().BeFalse();
    }
}
