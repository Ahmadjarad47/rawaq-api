using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Infrastructure.Outbox;

/// <summary>
/// Nightly at 03:00 Kuwait (00:00 UTC): deletes processed outbox rows older than the retention (7 days) in batches.
/// A session advisory lock makes it run on one instance only.
/// </summary>
public sealed partial class OutboxCleanupService(
    NpgsqlDataSource dataSource,
    IClock clock,
    IOptions<EventsOptions> options,
    ILogger<OutboxCleanupService> logger) : BackgroundService
{
    private const long LockKey = 7_301_001;
    private const int BatchSize = 5000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessorEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = clock.UtcNow;
                var next = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(1);
                await Task.Delay(next - now, stoppingToken);
                await RunOnceAsync(stoppingToken);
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

    /// <summary>Deletes the old processed rows; returns how many (0 when another instance holds the lock).</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var tryLock = new NpgsqlCommand("SELECT pg_try_advisory_lock($1)", connection))
        {
            tryLock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            if (!(bool)(await tryLock.ExecuteScalarAsync(cancellationToken))!)
            {
                return 0;
            }
        }

        try
        {
            var cutoff = clock.UtcNow.AddDays(-options.Value.RetentionDays);
            var total = 0;
            int deleted;
            do
            {
                await using var delete = new NpgsqlCommand(
                    """
                    DELETE FROM outbox.messages WHERE id IN (
                        SELECT id FROM outbox.messages WHERE processed_at IS NOT NULL AND occurred_at < $1 LIMIT $2)
                    """,
                    connection);
                delete.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = cutoff });
                delete.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Integer, Value = BatchSize });
                deleted = await delete.ExecuteNonQueryAsync(cancellationToken);
                total += deleted;
            }
            while (deleted == BatchSize);

            return total;
        }
        finally
        {
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
            unlock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            await unlock.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox cleanup failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
