using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Miarr.Api;
using Miarr.Bots;
using Miarr.Telegram;
using Xunit;

namespace Miarr.Tests;

public sealed class CommandTests : CommandFixture
{
    private Task<BotDto> BotAsync(long? personaId = null) => ConnectedBot.CreateAsync(Client, personaId: personaId);

    private async Task<string> AnswerAsync(long botId, string text) => (await ReceiveAsync(botId, text)).Single().Text;

    [Fact]
    public async Task Only_the_admins_and_the_account_itself_are_obeyed()
    {
        var bot = await BotAsync();

        (await ReceiveAsync(bot.Id, "/ping")).Should().ContainSingle().Which.Text.Should().Be("pong");
        (await ReceiveAsync(bot.Id, "/ping", sender: 666)).Should().BeEmpty();
        (await ReceiveAsync(bot.Id, "/ping", sender: 1000 + bot.Id)).Should().ContainSingle();
    }

    [Fact]
    public async Task Unknown_commands_and_plain_text_are_ignored()
    {
        var bot = await BotAsync();

        (await ReceiveAsync(bot.Id, "/inconnue")).Should().BeEmpty();
        (await ReceiveAsync(bot.Id, "bonjour")).Should().BeEmpty();
        (await ReceiveAsync(bot.Id, "/")).Should().BeEmpty();
        (await AnswerAsync(bot.Id, "/Ping@moi")).Should().Be("pong");
    }

    [Fact]
    public async Task Help_and_status_describe_the_bot()
    {
        var bot = await BotAsync();

        (await AnswerAsync(bot.Id, "/help")).Should().StartWith("Commandes : /help, /ping");
        (await AnswerAsync(bot.Id, "/status")).Should().Be("Bot Bot connecté — persona : aucun — jobs actifs : 0");
    }

    [Fact]
    public async Task Persona_lists_and_changes_the_persona()
    {
        var bot = await BotAsync();

        (await AnswerAsync(bot.Id, "/persona")).Split('\n').Should().HaveCount(3);
        (await AnswerAsync(bot.Id, "/persona Vincent Vega")).Should().Be("Persona : Vincent Vega");
        (await AnswerAsync(bot.Id, "/persona")).Should().Contain("Vincent Vega (actuel)");
        (await AnswerAsync(bot.Id, "/persona Zed")).Should().Be("Persona inconnu : Zed");
        var updated = await Client.GetFromJsonAsync<BotDto>($"/api/bots/{bot.Id}", Token);
        updated!.PersonaName.Should().Be("Vincent Vega");
    }

    [Fact]
    public async Task Ask_needs_a_persona_and_a_question()
    {
        var bot = await BotAsync();
        (await AnswerAsync(bot.Id, "/ask x")).Should().Be("Aucun persona configuré.");

        await AnswerAsync(bot.Id, "/persona Vincent Vega");

        (await AnswerAsync(bot.Id, "/ask")).Should().Be("Usage : /ask <question>");
        (await AnswerAsync(bot.Id, "/ask Ça va ?")).Should().Be("Réponse simulée à : Ça va ?");
    }

    [Fact]
    public async Task Sticker_pause_and_resume()
    {
        var bot = await BotAsync();

        (await ReceiveAsync(bot.Id, "/sticker")).Should().ContainSingle().Which.Sticker.Should().BeTrue();
        (await AnswerAsync(bot.Id, "/pause")).Should().Be("Jobs en pause.");
        (await AnswerAsync(bot.Id, "/resume")).Should().Be("Jobs relancés.");
        var activity = await Client.GetFromJsonAsync<ActivityDto[]>($"/api/activity?botId={bot.Id}", Token);
        activity!.Where(a => a.Kind == "command").Select(a => a.Summary).Should().Equal("/resume", "/pause", "/sticker");
    }

    [Fact]
    public async Task The_prefix_of_the_bot_is_used()
    {
        var bot = await BotAsync();
        var input = new BotInput(bot.Name, bot.PhoneNumber, bot.ApiId, "", null, "!", bot.AdminIds, false);
        await Client.PutAsJsonAsync($"/api/bots/{bot.Id}", input, Token);

        (await ReceiveAsync(bot.Id, "/ping")).Should().BeEmpty();
        (await AnswerAsync(bot.Id, "!ping")).Should().Be("pong");
    }

    [Fact]
    public async Task An_old_message_is_ignored()
    {
        var bot = await BotAsync();
        var runtime = Factory.Services.GetRequiredService<BotSupervisor>().GetConnected(bot.Id);
        var old = new IncomingMessage(Group, Admin, 999, "/ping", false, DateTimeOffset.UtcNow.AddMinutes(-3));

        await Factory.Services.GetRequiredService<IMessageHandler>().HandleAsync(runtime, old);

        Factory.Services.GetRequiredService<FakeTelegramHub>().Sent(bot.Id).Should().BeEmpty();
    }
}
