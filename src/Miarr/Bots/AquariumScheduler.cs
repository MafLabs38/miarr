namespace Miarr.Bots;

/// <summary>Looks every second for the aquariums whose turn has come.</summary>
public sealed class AquariumScheduler(AquariumRunner runner, TimeProvider time, ILogger<AquariumScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await runner.RunDueAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Aquariums failed");
            }
        }
    }
}
