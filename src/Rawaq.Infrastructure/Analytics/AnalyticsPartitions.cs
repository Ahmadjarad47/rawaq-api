using System.Globalization;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// R9: keeps the monthly partitions of <c>analytics.page_hits</c>: the current month and the next two exist (<c>CREATE TABLE IF NOT EXISTS ... PARTITION OF</c>), rows that landed in the
/// default partition and belong to a new month are moved into it, and partitions older than 13 months are detached and dropped. An advisory lock lets one instance work at a time.
/// </summary>
public sealed partial class AnalyticsPartitions(NpgsqlDataSource dataSource, IClock clock, ILogger<AnalyticsPartitions> logger)
{
    public const int RetentionMonths = 13;

    private const long LockKey = 7_301_010;

    public static string PartitionName(DateOnly month) =>
        $"page_hits_{month.Year.ToString("0000", CultureInfo.InvariantCulture)}_{month.Month.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>Creates the missing partitions and drops the expired ones; false when another instance holds the lock.</summary>
    public async Task<bool> EnsureAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var tryLock = new NpgsqlCommand("SELECT pg_try_advisory_lock($1)", connection))
        {
            tryLock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            if (!(bool)(await tryLock.ExecuteScalarAsync(cancellationToken))!)
            {
                return false;
            }
        }

        try
        {
            var first = new DateOnly(clock.Today.Year, clock.Today.Month, 1);
            for (var i = 0; i < 3; i++)
            {
                await EnsureMonthAsync(connection, first.AddMonths(i), cancellationToken);
            }

            await DropExpiredAsync(connection, first.AddMonths(-RetentionMonths), cancellationToken);
            return true;
        }
        finally
        {
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
            unlock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            await unlock.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    private static string Bound(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 00:00:00+03";

    private async Task EnsureMonthAsync(NpgsqlConnection connection, DateOnly month, CancellationToken cancellationToken)
    {
        var name = PartitionName(month);
        await using (var exists = new NpgsqlCommand($"SELECT to_regclass('analytics.{name}') IS NOT NULL", connection))
        {
            if ((bool)(await exists.ExecuteScalarAsync(cancellationToken))!)
            {
                return;
            }
        }

        // Rows of this month that fell into the default partition are moved first: the default partition cannot hold rows of a range that gets its own partition.
        var from = Bound(month);
        var to = Bound(month.AddMonths(1));
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var command = new NpgsqlCommand($"""
            CREATE TEMP TABLE moved_hits ON COMMIT DROP AS SELECT * FROM analytics.page_hits_default WHERE false;
            WITH d AS (DELETE FROM analytics.page_hits_default WHERE at >= '{from}' AND at < '{to}' RETURNING *) INSERT INTO moved_hits SELECT * FROM d;
            CREATE TABLE IF NOT EXISTS analytics.{name} PARTITION OF analytics.page_hits FOR VALUES FROM ('{from}') TO ('{to}');
            INSERT INTO analytics.page_hits SELECT * FROM moved_hits;
            """, connection, transaction))
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        LogCreated(logger, name);
    }

    private async Task DropExpiredAsync(NpgsqlConnection connection, DateOnly oldest, CancellationToken cancellationToken)
    {
        var names = new List<string>();
        await using (var list = new NpgsqlCommand("""
            SELECT c.relname FROM pg_inherits i JOIN pg_class c ON c.oid = i.inhrelid
            WHERE i.inhparent = 'analytics.page_hits'::regclass AND c.relname ~ '^page_hits_[0-9]{4}_[0-9]{2}$'
            """, connection))
        await using (var reader = await list.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                names.Add(reader.GetString(0));
            }
        }

        foreach (var name in names)
        {
            var month = new DateOnly(int.Parse(name.AsSpan(10, 4), CultureInfo.InvariantCulture), int.Parse(name.AsSpan(15, 2), CultureInfo.InvariantCulture), 1);
            if (month >= oldest)
            {
                continue;
            }

            await using var drop = new NpgsqlCommand($"ALTER TABLE analytics.page_hits DETACH PARTITION analytics.{name}; DROP TABLE analytics.{name};", connection);
            await drop.ExecuteNonQueryAsync(cancellationToken);
            LogDropped(logger, name);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Created analytics partition {Name}")]
    private static partial void LogCreated(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dropped expired analytics partition {Name}")]
    private static partial void LogDropped(ILogger logger, string name);
}
