using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.Infrastructure.Crm;

/// <summary>
/// R10: nightly at 03:00 Kuwait (00:00 UTC) deletes the activity lines older than <c>Activities:RetentionDays</c> (180 by default), 5000 rows at a
/// time so a big backlog never holds a long lock, then drops the <c>activities</c> cache tag once. The bulk delete bypasses the change tracker, so no
/// events are written for it. An advisory lock makes it run on one instance only.
/// </summary>
public sealed partial class ActivityRetentionService(
    NpgsqlDataSource dataSource,
    IClock clock,
    ICacheService cache,
    IOptions<EventsOptions> events,
    IOptions<ActivityOptions> options,
    ILogger<ActivityRetentionService> logger) : BackgroundService
{
    public const int BatchSize = 5000;

    private const long LockKey = 7_301_004;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!events.Value.ProcessorEnabled)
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
                await RunOnceAsync(TimeSpan.FromDays(Math.Max(1, options.Value.RetentionDays)), stoppingToken);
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

    /// <summary>Deletes the lines older than <paramref name="retention"/>; returns how many (0 when another instance holds the lock).</summary>
    public async Task<int> RunOnceAsync(TimeSpan retention, CancellationToken cancellationToken)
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
            var cutoff = clock.UtcNow - retention;
            var total = 0;
            int batch;
            do
            {
                await using var delete = new NpgsqlCommand(
                    "DELETE FROM crm.activities WHERE id IN (SELECT id FROM crm.activities WHERE at < $1 LIMIT $2)", connection);
                delete.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = cutoff });
                delete.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Integer, Value = BatchSize });
                batch = await delete.ExecuteNonQueryAsync(cancellationToken);
                total += batch;
            }
            while (batch == BatchSize);

            if (total > 0)
            {
                await cache.RemoveByTagAsync("activities", cancellationToken);
            }

            return total;
        }
        finally
        {
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
            unlock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            await unlock.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Activity retention failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
