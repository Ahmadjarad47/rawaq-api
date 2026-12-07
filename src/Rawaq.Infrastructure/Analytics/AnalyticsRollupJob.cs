using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>R10: every day at 00:20 Kuwait rolls up the previous day (and redoes the two before it).</summary>
public sealed partial class AnalyticsRollupJob(
    AnalyticsRollup rollup,
    IClock clock,
    IOptions<EventsOptions> events,
    IOptions<AnalyticsOptions> options,
    ILogger<AnalyticsRollupJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!events.Value.ProcessorEnabled || !options.Value.JobsEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(AnalyticsSchedule.UntilNext(clock.UtcNow, 0, 20), stoppingToken);
                await rollup.RunAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The analytics rollup failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
