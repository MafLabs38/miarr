using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Miarr.Bots;
using Miarr.Data;
using Miarr.Telegram;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Miarr.Tests;

public sealed class SessionKeeperTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public SessionKeeperTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private SessionKeeper Keeper => _factory.Services.GetRequiredService<SessionKeeper>();

    private ITelegramSessionFactory Sessions => _factory.Services.GetRequiredService<ITelegramSessionFactory>();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<BotDto> GetAsync(long botId) =>
        (await _client.GetFromJsonAsync<BotDto>($"/api/bots/{botId}", Token))!;

    private IEnumerable<string> Summaries(long botId) =>
        _factory.Services.GetRequiredService<ActivityRepository>().GetLatest(botId, 50).Select(a => a.Summary);

    [Fact]
    public async Task A_connected_account_gets_a_backup_session_without_anyone_typing_its_code()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        (await GetAsync(bot.Id)).HasBackupSession.Should().BeFalse();

        await Keeper.TickAsync();

        (await GetAsync(bot.Id)).HasBackupSession.Should().BeTrue();
        Summaries(bot.Id).Should().Contain("Session de secours créée");
    }

    [Fact]
    public async Task A_session_closed_by_Telegram_is_opened_again_with_the_backup()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        await Keeper.TickAsync();

        Sessions.DeleteSession(bot.Id);
        await Keeper.TickAsync();

        (await GetAsync(bot.Id)).Connection.State.Should().Be("Connected");
        Summaries(bot.Id).Should().Contain(["Session fermée par Telegram", "Reconnecté automatiquement"]);
    }

    [Fact]
    public async Task A_session_closed_twice_in_a_row_is_left_closed()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        await Keeper.TickAsync();
        Sessions.DeleteSession(bot.Id);
        await Keeper.TickAsync();

        Sessions.DeleteSession(bot.Id);
        await Keeper.TickAsync();

        (await GetAsync(bot.Id)).Connection.State.Should().Be("Stopped");
    }

    [Fact]
    public async Task The_code_asked_by_a_manual_connection_is_typed_from_the_backup()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        await Keeper.TickAsync();
        await _client.PostAsync($"/api/bots/{bot.Id}/disconnect", null, Token);
        Sessions.DeleteSession(bot.Id);
        await _client.PostAsync($"/api/bots/{bot.Id}/connect", null, Token);
        (await GetAsync(bot.Id)).Connection.State.Should().Be("CodeRequired");

        await Keeper.TickAsync();

        (await GetAsync(bot.Id)).Connection.State.Should().Be("Connected");
    }

    [Fact]
    public async Task An_account_with_a_password_gets_no_backup_and_says_why()
    {
        var bot = await ConnectedBot.CreateAsync(_client, "+33600000099");
        await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/login", new LoginInput("secret"), Token);

        await Keeper.TickAsync();

        (await GetAsync(bot.Id)).HasBackupSession.Should().BeFalse();
        Summaries(bot.Id).Should().Contain("Pas de session de secours : ce compte a un mot de passe à deux facteurs");
    }

    [Fact]
    public async Task A_disconnected_account_is_left_alone()
    {
        var bot = await ConnectedBot.CreateAsync(_client);
        await Keeper.TickAsync();
        await _client.PostAsync($"/api/bots/{bot.Id}/disconnect", null, Token);

        await Keeper.TickAsync();

        (await GetAsync(bot.Id)).Connection.State.Should().Be("Stopped");
    }
}
