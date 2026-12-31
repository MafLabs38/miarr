using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class CustomCommandTests : CommandFixture
{
    private Task<HttpResponseMessage> CreateAsync(long botId, string name, string kind = "text", string response = "Au 5, rue du Pont", bool enabled = true) =>
        Client.PostAsJsonAsync($"/api/bots/{botId}/commands", new CommandInput(name, kind, response, enabled), Token);

    [Fact]
    public async Task A_text_command_answers_its_text()
    {
        var bot = await ConnectedBot.CreateAsync(Client);
        await CreateAsync(bot.Id, "Adresse");

        (await ReceiveAsync(bot.Id, "/adresse")).Should().ContainSingle().Which.Text.Should().Be("Au 5, rue du Pont");
        (await ReceiveAsync(bot.Id, "/adresse", sender: 666)).Should().BeEmpty();
    }

    [Fact]
    public async Task A_persona_command_asks_the_persona()
    {
        var bot = await ConnectedBot.CreateAsync(Client);
        await CreateAsync(bot.Id, "traduis", "persona", "Traduis en anglais :");

        (await ReceiveAsync(bot.Id, "/traduis bonjour")).Single().Text.Should().Be("Aucun persona configuré.");

        await ReceiveAsync(bot.Id, "/persona Vincent Vega");

        (await ReceiveAsync(bot.Id, "/traduis bonjour")).Single().Text.Should().Be("Réponse simulée à : Traduis en anglais :\nbonjour");
    }

    [Fact]
    public async Task A_disabled_command_is_silent_and_not_listed()
    {
        var bot = await ConnectedBot.CreateAsync(Client);
        await CreateAsync(bot.Id, "active");
        await CreateAsync(bot.Id, "inactive", enabled: false);

        (await ReceiveAsync(bot.Id, "/inactive")).Should().BeEmpty();
        (await ReceiveAsync(bot.Id, "/help")).Single().Text.Should().Contain("/active").And.NotContain("/inactive");
    }

    [Fact]
    public async Task The_api_validates_names_and_updates_a_command()
    {
        var bot = await ConnectedBot.CreateAsync(Client);

        var created = await CreateAsync(bot.Id, "adresse");
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var command = (await created.Content.ReadFromJsonAsync<CommandDto>(Token))!;

        (await CreateAsync(bot.Id, "ping")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CreateAsync(bot.Id, "deux mots")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CreateAsync(bot.Id, "x", "autre")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CreateAsync(bot.Id, "x", response: " ")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CreateAsync(bot.Id, "ADRESSE")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CreateAsync(999, "x")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var updated = await Client.PutAsJsonAsync($"/api/commands/{command.Id}", new CommandInput("adresse", "text", "Ailleurs", true), Token);
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await Client.GetFromJsonAsync<CommandDto[]>($"/api/bots/{bot.Id}/commands", Token);
        list!.Single().Response.Should().Be("Ailleurs");

        (await Client.DeleteAsync($"/api/commands/{command.Id}", Token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Client.DeleteAsync($"/api/commands/{command.Id}", Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
