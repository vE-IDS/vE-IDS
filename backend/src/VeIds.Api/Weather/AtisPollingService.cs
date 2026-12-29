using VeIds.Api.Hubs;

namespace VeIds.Api.Weather;

public sealed class AtisPollingService(
    AtisConnectionTracker tracker,
    WeatherService weatherService,
    ILogger<AtisPollingService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            if (tracker.Count == 0)
                continue;

            try
            {
                await weatherService.RefreshFeedAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "ATIS background refresh failed");
            }
        }
    }
}
