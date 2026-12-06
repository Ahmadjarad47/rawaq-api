using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Rawaq.Infrastructure.Outbox;

/// <summary>
/// Background publisher of the outbox. Wakes on <c>LISTEN outbox</c> (a dedicated connection) or every second, then publishes
/// batches until none is left. Failures back off exponentially up to 30 seconds and never stop the host.
/// </summary>
public sealed partial class OutboxProcessor(
    NpgsqlDataSource dataSource,
    OutboxBatchProcessor batches,
    IOptions<EventsOptions> options,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessorEnabled)
        {
            return;
        }

        using var wake = new SemaphoreSlim(0, int.MaxValue);
        _ = ListenAsync(wake, stoppingToken);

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

                await wake.WaitAsync(TimeSpan.FromSeconds(1), stoppingToken);
                while (wake.CurrentCount > 0)
                {
                    wake.Wait(0, CancellationToken.None);
                }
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

    private async Task ListenAsync(SemaphoreSlim wake, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await dataSource.OpenConnectionAsync(stoppingToken);
                connection.Notification += (_, _) => wake.Release();
                await using (var listen = new NpgsqlCommand("LISTEN outbox", connection))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken);
                }

                while (!stoppingToken.IsCancellationRequested)
                {
                    await connection.WaitAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // The one-second poll keeps the outbox moving while the listener reconnects.
                LogListenFailed(logger, ex);
                await DelayQuietlyAsync(TimeSpan.FromSeconds(2), stoppingToken);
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox LISTEN connection failed; reconnecting")]
    private static partial void LogListenFailed(ILogger logger, Exception exception);
}
