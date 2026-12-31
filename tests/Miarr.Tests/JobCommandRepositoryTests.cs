using AwesomeAssertions;
using Microsoft.Data.Sqlite;
using Miarr.Data;
using Xunit;

namespace Miarr.Tests;

public class JobCommandRepositoryTests
{
    private static BotJob SampleJob(long botId) => new()
    {
        BotId = botId,
        Kind = JobKinds.PersonaReply,
        ChatId = -100123,
        MinMinutes = 15,
        MaxMinutes = 45,
        MinMessageLength = 20,
        Enabled = true,
        NextRunAt = "2026-01-01T01:00:00Z",
        LastRunAt = "2026-01-01T00:00:00Z",
        LastError = "boom",
    };

    [Fact]
    public void Job_round_trip_keeps_all_fields()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var jobs = new JobRepository(temp.Database);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        var id = jobs.Insert(SampleJob(botId));

        var job = jobs.Get(id);
        job.Should().NotBeNull();
        job.BotId.Should().Be(botId);
        job.Kind.Should().Be(JobKinds.PersonaReply);
        job.ChatId.Should().Be(-100123);
        job.MinMinutes.Should().Be(15);
        job.MaxMinutes.Should().Be(45);
        job.MinMessageLength.Should().Be(20);
        job.Enabled.Should().BeTrue();
        job.NextRunAt.Should().Be("2026-01-01T01:00:00Z");
        job.LastRunAt.Should().Be("2026-01-01T00:00:00Z");
        job.LastError.Should().Be("boom");

        jobs.GetByBot(botId).Should().HaveCount(1);

        job.MinMinutes = 5;
        jobs.Update(job).Should().BeTrue();
        jobs.Get(id)!.MinMinutes.Should().Be(5);

        jobs.Delete(id).Should().BeTrue();
        jobs.Get(id).Should().BeNull();
    }

    [Fact]
    public void SetRun_updates_the_three_run_columns()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var jobs = new JobRepository(temp.Database);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        var id = jobs.Insert(SampleJob(botId));

        jobs.SetRun(id, "2026-01-02T00:00:00Z", "2026-01-01T00:00:00Z", null);
        var job = jobs.Get(id);
        job!.NextRunAt.Should().Be("2026-01-02T00:00:00Z");
        job.LastRunAt.Should().Be("2026-01-01T00:00:00Z");
        job.LastError.Should().BeNull();
    }

    [Fact]
    public void Disabling_a_bot_clears_enabled_jobs_and_count()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var jobs = new JobRepository(temp.Database);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        jobs.Insert(SampleJob(botId));
        jobs.Insert(SampleJob(botId));
        jobs.CountEnabled(botId).Should().Be(2);

        jobs.SetEnabledForBot(botId, false);
        jobs.CountEnabled(botId).Should().Be(0);
        jobs.GetByBot(botId).Should().AllSatisfy(job => job.NextRunAt.Should().BeNull());

        jobs.SetEnabledForBot(botId, true);
        jobs.CountEnabled(botId).Should().Be(2);
    }

    [Fact]
    public void GetEnabled_ignores_disabled_jobs_of_other_bots()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var jobs = new JobRepository(temp.Database);

        var botA = bots.Insert(new Bot { Name = "a", PhoneNumber = "1" });
        var botB = bots.Insert(new Bot { Name = "b", PhoneNumber = "2" });
        var enabledId = jobs.Insert(SampleJob(botA));
        var disabledId = jobs.Insert(SampleJob(botB));
        jobs.SetEnabledForBot(botB, false);

        jobs.GetEnabled().Select(job => job.Id).Should().BeEquivalentTo([enabledId]);
        jobs.GetEnabled().Should().NotContain(job => job.Id == disabledId);
    }

    [Fact]
    public void Find_locates_a_command_by_bot_and_name()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var commands = new CommandRepository(temp.Database);

        var botA = bots.Insert(new Bot { Name = "a", PhoneNumber = "1" });
        var botB = bots.Insert(new Bot { Name = "b", PhoneNumber = "2" });
        var id = commands.Insert(new BotCommand
        {
            BotId = botA,
            Name = "help",
            Kind = CommandKinds.Text,
            Response = "voici l'aide",
        });

        commands.Find(botA, "help").Should().NotBeNull();
        commands.Find(botA, "help")!.Id.Should().Be(id);
        commands.Find(botB, "help").Should().BeNull();
        commands.Find(botA, "inconnu").Should().BeNull();

        commands.GetByBot(botA).Should().HaveCount(1);
        commands.Delete(id).Should().BeTrue();
        commands.Get(id).Should().BeNull();
    }

    [Fact]
    public void Two_commands_with_the_same_name_on_one_bot_throw()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var commands = new CommandRepository(temp.Database);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        commands.Insert(new BotCommand { BotId = botId, Name = "help", Response = "a" });

        var act = () => commands.Insert(new BotCommand { BotId = botId, Name = "help", Response = "b" });
        act.Should().Throw<SqliteException>();
    }

    [Fact]
    public void Deleting_a_bot_deletes_its_jobs_and_commands()
    {
        using var temp = new TempDatabase();
        var bots = new BotRepository(temp.Database);
        var jobs = new JobRepository(temp.Database);
        var commands = new CommandRepository(temp.Database);

        var botId = bots.Insert(new Bot { Name = "bot", PhoneNumber = "1" });
        jobs.Insert(SampleJob(botId));
        commands.Insert(new BotCommand { BotId = botId, Name = "help", Response = "a" });

        bots.Delete(botId);
        jobs.GetByBot(botId).Should().BeEmpty();
        commands.GetByBot(botId).Should().BeEmpty();
    }
}
