using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// R11: while at least one client is connected to this instance, every 2 seconds read the gauges from Redis (the same numbers on every instance) and send them as a
/// <c>pulse</c> frame; a <c>: keep-alive</c> comment goes out every 15 seconds.
/// </summary>
public sealed partial class AnalyticsPulseService(AnalyticsBroker broker, AnalyticsSnapshotService snapshots, ILogger<AnalyticsPulseService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(AnalyticsContract.PulseMilliseconds));
        var keepAlive = Stopwatch.StartNew();
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (broker.ClientCount == 0)
                {
                    keepAlive.Restart();
                    continue;
                }

                try
                {
                    var pulse = await snapshots.PulseAsync();
                    broker.Broadcast(new AnalyticsFrame("event: pulse\ndata: " + pulse + "\n\n", null));
                    if (keepAlive.ElapsedMilliseconds >= AnalyticsContract.KeepAliveMilliseconds)
                    {
                        broker.Broadcast(new AnalyticsFrame(": keep-alive\n\n", null));
                        keepAlive.Restart();
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogFailed(logger, ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // stopping
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The analytics pulse failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
