using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Infrastructure.Persistence.Outbox;

namespace Rawaq.Infrastructure.Outbox;

/// <summary>
/// Background publisher of the outbox. Wakes when a transaction on this instance commits outbox rows (<see cref="OutboxSignal"/>)
/// or every second (rows written by another instance, or left by a crash), then publishes batches until none is left.
/// Failures back off exponentially up to 30 seconds and never stop the host.
/// </summary>
public sealed partial class OutboxProcessor(
    OutboxSignal signal,
    OutboxBatchProcessor batches,
    IOptions<EventsOptions> options,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessorEnabled)
        {
            return;
        }

        var backoff = TimeSpan.Zero;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await batches.ProcessBatchAsync(stoppingToken);
                if (result.Failed)
                {
                    backoff = backoff == TimeSpan.Zero ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(Math.Min(backoff.TotalSeconds * 2, 30));
                    await Task.Delay(backoff, stoppingToken);
                    continue;
                }

                backoff = TimeSpan.Zero;
                if (result.Published >= options.Value.BatchSize)
                {
                    continue;
                }

                await signal.WaitAsync(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogLoopFailed(logger, ex);
                backoff = backoff == TimeSpan.Zero ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(Math.Min(backoff.TotalSeconds * 2, 30));
                await DelayQuietlyAsync(backoff, stoppingToken);
            }
        }
    }

    private static async Task DelayQuietlyAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            // stopping
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox processing failed; retrying")]
    private static partial void LogLoopFailed(ILogger logger, Exception exception);
}
