namespace Miarr.Bots;

/// <summary>Checks the Telegram sessions every half minute; one tick at a time.</summary>
public sealed class SessionKeeperScheduler(SessionKeeper keeper, TimeProvider time, ILogger<SessionKeeperScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await keeper.TickAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Session keeping failed");
            }
        }
    }
}
