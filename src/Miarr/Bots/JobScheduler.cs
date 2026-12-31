namespace Miarr.Bots;

/// <summary>Looks for due jobs every ten seconds.</summary>
public sealed class JobScheduler(JobRunner runner, TimeProvider time, ILogger<JobScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await runner.RunDueAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Scheduled jobs failed");
            }
        }
    }
}
