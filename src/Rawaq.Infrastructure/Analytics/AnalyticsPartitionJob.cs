using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>R9: ensures the partitions at start-up (always) and every day at 00:10 Kuwait.</summary>
public sealed partial class AnalyticsPartitionJob(
    AnalyticsPartitions partitions,
    IClock clock,
    IOptions<EventsOptions> events,
    IOptions<AnalyticsOptions> options,
    ILogger<AnalyticsPartitionJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunAsync(stoppingToken);
        if (!events.Value.ProcessorEnabled || !options.Value.JobsEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(AnalyticsSchedule.UntilNext(clock.UtcNow, 0, 10), stoppingToken);
                await RunAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await partitions.EnsureAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Maintaining the analytics partitions failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
