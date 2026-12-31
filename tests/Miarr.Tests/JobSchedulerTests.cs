using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Miarr.Api;
using Miarr.Bots;
using Miarr.Telegram;
using Xunit;

namespace Miarr.Tests;

public sealed class JobSchedulerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Enabled_jobs_of_connected_bots_run_when_due()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var factory = new ApiFactory();
        await using var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(time)));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Requested-With", "miarr");
        var bot = await ConnectedBot.CreateAsync(client);
        await client.PostAsJsonAsync($"/api/bots/{bot.Id}/jobs", new JobInput("sticker", 3001, 1, 1, 0, true), Token);
        await client.PostAsJsonAsync($"/api/bots/{bot.Id}/jobs", new JobInput("sticker", 3001, 1, 1, 0, false), Token);
        var runner = app.Services.GetRequiredService<JobRunner>();
        var hub = app.Services.GetRequiredService<FakeTelegramHub>();

        await runner.RunDueAsync();
        hub.Sent(bot.Id).Should().BeEmpty();

        time.Advance(TimeSpan.FromMinutes(2));
        await runner.RunDueAsync();

        hub.Sent(bot.Id).Should().ContainSingle();
        var jobs = await client.GetFromJsonAsync<JobDto[]>($"/api/bots/{bot.Id}/jobs", Token);
        jobs![1].NextRunAt.Should().BeNull();

        await client.PostAsync($"/api/bots/{bot.Id}/disconnect", null, Token);
        time.Advance(TimeSpan.FromMinutes(2));
        await runner.RunDueAsync();
        hub.Sent(bot.Id).Should().ContainSingle();
    }
}
