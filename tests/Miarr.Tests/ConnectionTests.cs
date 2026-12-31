using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Miarr.Api;
using Miarr.Bots;
using Xunit;

namespace Miarr.Tests;

public sealed class ConnectionTests : IAsyncDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ConnectionTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private static BotInput Input(string phone, bool autoConnect = false) =>
        new("Bot", phone, 1, "0123456789abcdef0123456789abcdef", null, "/", [], autoConnect);

    private async Task<BotDto> CreateAsync(string phone = "+33600000001", bool autoConnect = false)
    {
        var response = await _client.PostAsJsonAsync("/api/bots", Input(phone, autoConnect), Token);
        return (await response.Content.ReadFromJsonAsync<BotDto>(Token))!;
    }

    private async Task<ConnectionDto> ConnectAsync(long id)
    {
        var response = await _client.PostAsync($"/api/bots/{id}/connect", null, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ConnectionDto>(Token))!;
    }

    private async Task<ConnectionDto> LoginAsync(long id, string value)
    {
        var response = await _client.PostAsJsonAsync($"/api/bots/{id}/login", new LoginInput(value), Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ConnectionDto>(Token))!;
    }

    private async Task<BotDto> GetAsync(long id) => (await _client.GetFromJsonAsync<BotDto>($"/api/bots/{id}", Token))!;

    [Fact]
    public async Task A_wrong_code_keeps_the_step_and_the_right_one_connects()
    {
        var bot = await CreateAsync();

        (await ConnectAsync(bot.Id)).State.Should().Be("CodeRequired");

        var refused = await LoginAsync(bot.Id, "00000");
        refused.State.Should().Be("CodeRequired");
        refused.Error.Should().NotBeNull();

        var connected = await LoginAsync(bot.Id, "12345");
        connected.State.Should().Be("Connected");
        connected.UserId.Should().NotBeNull();
        connected.Error.Should().BeNull();
        (await GetAsync(bot.Id)).Connection.State.Should().Be("Connected");
    }

    [Fact]
    public async Task An_account_with_a_password_asks_for_it_after_the_code()
    {
        var bot = await CreateAsync("+33600000099");
        await ConnectAsync(bot.Id);

        (await LoginAsync(bot.Id, "12345")).State.Should().Be("PasswordRequired");
        (await LoginAsync(bot.Id, "secret")).State.Should().Be("Connected");
    }

    [Fact]
    public async Task Bots_are_independent()
    {
        var first = await CreateAsync("+33600000001");
        var second = await CreateAsync("+33600000002");

        await ConnectAsync(first.Id);
        await LoginAsync(first.Id, "12345");

        (await GetAsync(second.Id)).Connection.State.Should().Be("Stopped");
    }

    [Fact]
    public async Task Reconnecting_does_not_ask_for_a_code_again()
    {
        var bot = await CreateAsync();
        await ConnectAsync(bot.Id);
        await LoginAsync(bot.Id, "12345");

        await _client.PostAsync($"/api/bots/{bot.Id}/disconnect", null, Token);
        (await GetAsync(bot.Id)).Connection.State.Should().Be("Stopped");

        (await ConnectAsync(bot.Id)).State.Should().Be("Connected");
    }

    [Fact]
    public async Task Changing_the_number_forgets_the_session()
    {
        var bot = await CreateAsync();
        await ConnectAsync(bot.Id);
        await LoginAsync(bot.Id, "12345");

        await _client.PutAsJsonAsync($"/api/bots/{bot.Id}", Input("+33600000003"), Token);

        (await GetAsync(bot.Id)).Connection.State.Should().Be("Stopped");
        (await ConnectAsync(bot.Id)).State.Should().Be("CodeRequired");
    }

    [Fact]
    public async Task Login_without_connect_is_a_conflict_and_an_unknown_bot_is_not_found()
    {
        var bot = await CreateAsync();

        var login = await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/login", new LoginInput("12345"), Token);
        var connect = await _client.PostAsync("/api/bots/999/connect", null, Token);
        var empty = await _client.PostAsJsonAsync($"/api/bots/{bot.Id}/login", new LoginInput("  "), Token);

        login.StatusCode.Should().Be(HttpStatusCode.Conflict);
        connect.StatusCode.Should().Be(HttpStatusCode.NotFound);
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Auto_connect_restores_a_logged_in_bot()
    {
        var bot = await CreateAsync(autoConnect: true);
        await ConnectAsync(bot.Id);
        await LoginAsync(bot.Id, "12345");
        await _client.PostAsync($"/api/bots/{bot.Id}/disconnect", null, Token);

        await _factory.Services.GetRequiredService<BotSupervisor>().AutoConnectAsync();

        (await GetAsync(bot.Id)).Connection.State.Should().Be("Connected");
    }
}
