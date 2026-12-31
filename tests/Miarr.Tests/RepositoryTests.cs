using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Miarr.Data;
using Xunit;

namespace Miarr.Tests;

public class RepositoryTests
{
    [Fact]
    public void Persona_round_trip_keeps_all_fields()
    {
        using var temp = new TempDatabase();
        var personas = new PersonaRepository(temp.Database);

        var id = personas.Insert(new Persona
        {
            Name = "Mia",
            SystemPrompt = "prompt",
            Model = "gpt-4o-mini",
            Temperature = 0.3,
            MaxTokens = 123,
        });

        var persona = personas.Get(id);
        persona.Should().NotBeNull();
        persona.Name.Should().Be("Mia");
        persona.SystemPrompt.Should().Be("prompt");
        persona.Model.Should().Be("gpt-4o-mini");
        persona.Temperature.Should().Be(0.3);
        persona.MaxTokens.Should().Be(123);

        persona.Name = "Mia2";
        personas.Update(persona).Should().BeTrue();
        personas.Get(id)!.Name.Should().Be("Mia2");

        personas.Delete(id).Should().BeTrue();
        personas.Get(id).Should().BeNull();
    }

    [Fact]
    public void FindByName_is_case_insensitive()
    {
        using var temp = new TempDatabase();
        var personas = new PersonaRepository(temp.Database);
        personas.Insert(new Persona { Name = "Mia Wallace" });

        personas.FindByName("mia wallace").Should().NotBeNull();
        personas.FindByName("MIA WALLACE").Should().NotBeNull();
        personas.FindByName("inconnu").Should().BeNull();
    }

    [Fact]
    public void Deleting_a_persona_sets_bot_persona_id_to_null()
    {
        using var temp = new TempDatabase();
        var personas = new PersonaRepository(temp.Database);
        var bots = new BotRepository(temp.Database);

        var personaId = personas.Insert(new Persona { Name = "Mia" });
        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        bots.SetPersona(botId, personaId);
        bots.Get(botId)!.PersonaId.Should().Be(personaId);

        personas.Delete(personaId);
        bots.Get(botId)!.PersonaId.Should().BeNull();
    }

    [Fact]
    public void Bot_round_trip_keeps_admin_ids_and_auto_connect()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);

        var id = bots.Insert(new Bot
        {
            Name = "bot",
            PhoneNumber = "+1234",
            ApiId = 42,
            ApiHash = "hash",
            AdminIds = "1,2,3",
            AutoConnect = true,
            CreatedAt = "2026-01-01T00:00:00Z",
        });

        var bot = bots.Get(id);
        bot.Should().NotBeNull();
        bot.AdminIds.Should().Be("1,2,3");
        bot.AutoConnect.Should().BeTrue();
        bot.PhoneNumber.Should().Be("+1234");

        bots.FindByPhone("+1234").Should().NotBeNull();
        bots.FindByPhone("+9999").Should().BeNull();
    }

    [Fact]
    public void Deleting_a_bot_deletes_its_activity()
    {
        using var temp = new TempDatabase();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var bots = new BotRepository(temp.Database);
        var activity = new ActivityRepository(temp.Database, time);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        activity.Add(botId, "message", "hello");
        activity.GetLatest(botId, 10).Should().HaveCount(1);

        bots.Delete(botId);
        activity.GetLatest(botId, 10).Should().BeEmpty();
    }

    [Fact]
    public void Activity_keeps_only_the_500_latest_rows_per_bot()
    {
        using var temp = new TempDatabase();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var bots = new BotRepository(temp.Database);
        var activity = new ActivityRepository(temp.Database, time);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        for (var i = 1; i <= 501; i++)
        {
            activity.Add(botId, "message", "row " + i);
        }

        var latest = activity.GetLatest(botId, 1000);
        latest.Should().HaveCount(500);
        latest[0].Summary.Should().Be("row 501");
        latest[^1].Summary.Should().Be("row 2");
    }

    [Fact]
    public void Seed_twice_leaves_three_personas()
    {
        using var temp = new TempDatabase();
        var personas = new PersonaRepository(temp.Database);

        DefaultPersonas.Seed(personas);
        DefaultPersonas.Seed(personas);

        personas.GetAll().Should().HaveCount(3);
    }
}
