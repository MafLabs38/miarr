using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class JobTests : IAsyncDisposable
{
    private const long Alice = 2001;

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public JobTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private async Task<BotDto> BotAsync(bool withPersona = true)
    {
        var personas = await _client.GetFromJsonAsync<PersonaDto[]>("/api/personas", Token);
        return await ConnectedBot.CreateAsync(_client, personaId: withPersona ? personas![0].Id : null);
    }

    private Task<HttpResponseMessage> CreateAsync(long botId, string kind = "persona_reply", int min = 5, int max = 10) =>
        _client.PostAsJsonAsync($"/api/bots/{botId}/jobs", new JobInput(kind, Alice, min, max, 10, true), Token);

    private async Task<JobDto> JobAsync(long botId, string kind = "persona_reply") =>
        (await (await CreateAsync(botId, kind)).Content.ReadFromJsonAsync<JobDto>(Token))!;

    private async Task<JobDto> RunAsync(long jobId)
    {
        var response = await _client.PostAsync($"/api/jobs/{jobId}/run", null, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JobDto>(Token))!;
    }

    private async Task<SentDto[]> SentAsync(long botId) =>
        (await _client.GetFromJsonAsync<SentDto[]>($"/api/dev/bots/{botId}/sent", Token))!;

    [Fact]
    public async Task A_reply_job_answers_a_message_once()
    {
        var bot = await BotAsync();
        var job = await JobAsync(bot.Id);

        var ran = await RunAsync(job.Id);
        await RunAsync(job.Id);

        ran.LastRunAt.Should().NotBeNull();
        ran.NextRunAt.Should().NotBeNull();
        ran.LastError.Should().BeNull();
        (await SentAsync(bot.Id)).Should().ContainSingle().Which.Text.Should().StartWith("Réponse simulée à : Salut");
    }

    [Fact]
    public async Task A_reply_job_without_a_persona_reports_it()
    {
        var bot = await BotAsync(withPersona: false);
        var job = await JobAsync(bot.Id);

        var ran = await RunAsync(job.Id);

        ran.LastError.Should().Contain("Aucun persona");
        (await SentAsync(bot.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_sticker_job_sends_a_sticker()
    {
        var bot = await BotAsync();
        var job = await JobAsync(bot.Id, "sticker");

        await RunAsync(job.Id);

        (await SentAsync(bot.Id)).Should().ContainSingle().Which.Sticker.Should().BeTrue();
    }

    [Fact]
    public async Task A_job_of_a_stopped_bot_cannot_run()
    {
        var bot = await BotAsync();
        var job = await JobAsync(bot.Id);
        await _client.PostAsync($"/api/bots/{bot.Id}/disconnect", null, Token);

        var response = await _client.PostAsync($"/api/jobs/{job.Id}/run", null, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task The_api_validates_updates_and_deletes()
    {
        var bot = await BotAsync();

        (await CreateAsync(bot.Id, min: 20, max: 10)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CreateAsync(bot.Id, "autre")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CreateAsync(999)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var job = await JobAsync(bot.Id);
        await RunAsync(job.Id);
        var updated = await _client.PutAsJsonAsync($"/api/jobs/{job.Id}", new JobInput("sticker", Alice, 1, 1, 0, false), Token);
        (await updated.Content.ReadFromJsonAsync<JobDto>(Token))!.NextRunAt.Should().BeNull();
        var list = await _client.GetFromJsonAsync<JobDto[]>($"/api/bots/{bot.Id}/jobs", Token);
        list!.Single().Kind.Should().Be("sticker");

        (await _client.DeleteAsync($"/api/jobs/{job.Id}", Token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.PostAsync($"/api/jobs/{job.Id}/run", null, Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
