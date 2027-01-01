using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class AquariumApiTests : IDisposable
{
    private const long Group = 3001;

    private const string Loop = "encore et encore et encore et encore et encore et encore";

    private ApiFactory _factory = new();
    private HttpClient _client;

    public AquariumApiTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static AquariumInput Input(long[] botIds, int maxInRow = 20, bool enabled = false) =>
        new("Bocal", Group, botIds, "fr", "", 5, 10, 12, maxInRow, true, enabled);

    private async Task<long[]> TwoBotsAsync()
    {
        var personas = (await _client.GetFromJsonAsync<PersonaDto[]>("/api/personas", Token))!;
        var first = await ConnectedBot.CreateAsync(_client, "+33600000001", personas.Single(p => p.Name == "Mia Wallace").Id);
        var second = await ConnectedBot.CreateAsync(_client, "+33600000002", personas.Single(p => p.Name == "Jules Winnfield").Id);
        return [first.Id, second.Id];
    }

    private async Task<AquariumDto> CreateAsync(AquariumInput input)
    {
        var response = await _client.PostAsJsonAsync("/api/aquariums", input, Token);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AquariumDto>(Token))!;
    }

    private async Task<AquariumDto> TurnAsync(long id)
    {
        var response = await _client.PostAsync($"/api/aquariums/{id}/turn", null, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AquariumDto>(Token))!;
    }

    private async Task<List<SentDto>> SentAsync(long botId) =>
        (await _client.GetFromJsonAsync<List<SentDto>>($"/api/dev/bots/{botId}/sent", Token))!;

    [Fact]
    public async Task The_bots_speak_in_turn()
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots));

        await TurnAsync(aquarium.Id);
        var afterOne = (await SentAsync(bots[0])).Count;
        await TurnAsync(aquarium.Id);
        await TurnAsync(aquarium.Id);
        await TurnAsync(aquarium.Id);

        var first = await SentAsync(bots[0]);
        var second = await SentAsync(bots[1]);
        (first.Count + second.Count).Should().Be(4);
        first.Count.Should().Be(2);
        afterOne.Should().BeInRange(0, 1);
        first.Concat(second).Should().OnlyContain(s => s.ChatId == Group);
    }

    /// <summary>Restarts the application with a model that says what the test needs.</summary>
    private ScriptedChatCompleter Script(params string[] replies)
    {
        _client.Dispose();
        _factory.Dispose();
        var completer = new ScriptedChatCompleter(replies);
        _factory = new ApiFactory(completer);
        _client = _factory.CreateApiClient();
        return completer;
    }

    [Fact]
    public async Task A_reply_that_loops_is_asked_again()
    {
        var model = Script(Loop, "Bonne idée.");
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots));

        var updated = await TurnAsync(aquarium.Id);

        model.Calls.Should().Be(2);
        updated.Note.Should().BeNull();
        (await SentAsync(bots[0])).Concat(await SentAsync(bots[1])).Should().ContainSingle().Which.Text.Should().Be("Bonne idée.");
    }

    [Fact]
    public async Task A_model_that_only_loops_says_nothing()
    {
        var model = Script(Loop);
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots));

        var updated = await TurnAsync(aquarium.Id);

        model.Calls.Should().Be(3);
        updated.Note.Should().Be("Réplique vide ou répétée, ignorée");
        (await SentAsync(bots[0])).Should().BeEmpty();
        (await SentAsync(bots[1])).Should().BeEmpty();
    }

    [Fact]
    public async Task A_human_message_is_answered_by_the_bot_it_names()
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots));
        await _client.PostAsJsonAsync($"/api/dev/bots/{bots[0]}/incoming", new DevIncomingInput(Group, 42, "Jules, tu es là ?"), Token);

        await TurnAsync(aquarium.Id);

        (await SentAsync(bots[0])).Should().BeEmpty();
        (await SentAsync(bots[1])).Should().ContainSingle().Which.Text.Should().Contain("Jules, tu es là ?");
    }

    [Fact]
    public async Task A_stopped_aquarium_says_nothing_by_itself()
    {
        var bots = await TwoBotsAsync();
        await CreateAsync(Input(bots, enabled: false));

        await _factory.Services.GetRequiredService<Miarr.Bots.AquariumRunner>().RunDueAsync(Token);

        (await SentAsync(bots[0])).Should().BeEmpty();
        (await SentAsync(bots[1])).Should().BeEmpty();
    }

    [Fact]
    public async Task The_bots_wait_for_a_human_after_too_many_messages_in_a_row()
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots, maxInRow: 1, enabled: true));
        var runner = _factory.Services.GetRequiredService<Miarr.Bots.AquariumRunner>();
        await runner.RunDueAsync(Token);
        runner.Reset(aquarium.Id);

        await runner.RunDueAsync(Token);

        ((await SentAsync(bots[0])).Count + (await SentAsync(bots[1])).Count).Should().Be(1);
        runner.Status(aquarium.Id).Note.Should().Contain("humain");
    }

    [Fact]
    public async Task Without_a_connected_bot_the_turn_says_why()
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots));
        foreach (var bot in bots)
        {
            await _client.PostAsync($"/api/bots/{bot}/disconnect", null, Token);
        }

        var updated = await TurnAsync(aquarium.Id);

        updated.Note.Should().Be("Aucun bot connecté avec un persona");
    }

    [Fact]
    public async Task It_is_listed_updated_and_deleted()
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots));

        var update = await _client.PutAsJsonAsync($"/api/aquariums/{aquarium.Id}", Input([bots[0]], enabled: true), Token);
        var listed = await _client.GetFromJsonAsync<AquariumDto[]>("/api/aquariums", Token);
        var deleted = await _client.DeleteAsync($"/api/aquariums/{aquarium.Id}", Token);

        update.StatusCode.Should().Be(HttpStatusCode.OK);
        listed.Should().ContainSingle().Which.BotIds.Should().Equal(bots[0]);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData("fr", 4, 10, 12)]
    [InlineData("fr", 20, 10, 12)]
    [InlineData("de", 5, 10, 12)]
    [InlineData("fr", 5, 10, 41)]
    public async Task Wrong_values_are_refused(string language, int min, int max, int history)
    {
        var bots = await TwoBotsAsync();
        var input = Input(bots) with { Language = language, MinSeconds = min, MaxSeconds = max, History = history };

        var response = await _client.PostAsJsonAsync("/api/aquariums", input, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_sticker_is_sent_by_one_of_the_bots_on_request()
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots) with { Stickers = true });

        var response = await _client.PostAsync($"/api/aquariums/{aquarium.Id}/sticker", null, Token);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var sent = (await SentAsync(bots[0])).Concat(await SentAsync(bots[1]));
        sent.Should().ContainSingle().Which.Sticker.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Stickers_follow_their_own_clock(bool stickers, int expected)
    {
        var bots = await TwoBotsAsync();
        var aquarium = await CreateAsync(Input(bots, enabled: true) with { Stickers = stickers, StickerMinMinutes = 1, StickerMaxMinutes = 1 });
        var runner = _factory.Services.GetRequiredService<Miarr.Bots.AquariumRunner>();

        await runner.RunDueAsync(Token); // plans the first sticker, sends none yet
        var atStart = await StickerCountAsync(bots);
        runner.Status(aquarium.Id).NextStickerAt.HasValue.Should().Be(stickers);

        atStart.Should().Be(0);
        if (stickers)
        {
            await _client.PostAsync($"/api/aquariums/{aquarium.Id}/sticker", null, Token);
        }

        (await StickerCountAsync(bots)).Should().Be(expected);
    }

    private async Task<int> StickerCountAsync(long[] bots) =>
        (await SentAsync(bots[0])).Concat(await SentAsync(bots[1])).Count(s => s.Sticker);

    [Fact]
    public async Task The_groups_list_says_which_bots_are_in_them()
    {
        var bots = await TwoBotsAsync();

        var groups = await _client.GetFromJsonAsync<GroupDto[]>("/api/groups", Token);

        groups.Should().HaveCount(2);
        groups.Single(g => g.Kind == "Group").BotIds.Should().Equal(bots);
        groups.Should().Contain(g => g.Kind == "Channel");
    }

    [Fact]
    public async Task A_wrong_sticker_interval_is_refused()
    {
        var bots = await TwoBotsAsync();

        var response = await _client.PostAsJsonAsync("/api/aquariums", Input(bots) with { StickerMinMinutes = 5, StickerMaxMinutes = 2 }, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_unknown_bot_is_refused()
    {
        var response = await _client.PostAsJsonAsync("/api/aquariums", Input([99]), Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Without_a_local_server_there_are_no_models()
    {
        var models = await _client.GetFromJsonAsync<ModelsDto>("/api/models", Token);

        models!.Managed.Should().BeFalse();
        models.Models.Should().BeEmpty();
    }
}
