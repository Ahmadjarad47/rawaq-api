using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// R10: the nightly rollup of <c>page_hits</c> into <c>daily_stats</c>. One <c>GROUP BY</c> over the range of the day (only that day's partition is read), written with
/// <c>INSERT ... ON CONFLICT (day) DO UPDATE</c> so running it again gives the same row. <c>uniques</c> is the exact distinct session count; the bounce rate and the session length come from
/// a per-session aggregation. The last three days are redone each night to cover late rows. An advisory lock lets one instance work at a time.
/// </summary>
public sealed partial class AnalyticsRollup(NpgsqlDataSource dataSource, ICacheService cache, IClock clock, ILogger<AnalyticsRollup> logger)
{
    public const int RedoDays = 3;

    private const long LockKey = 7_301_011;

    private const string Statement = """
        WITH h AS (
            SELECT session_id, at, page, source, device, region, step, new_session,
                   extract(hour FROM at AT TIME ZONE 'Asia/Kuwait')::int AS hr
            FROM analytics.page_hits
            WHERE at >= $2 AND at < $3 AND day = $1),
        s AS (
            SELECT session_id, count(*) AS views, extract(epoch FROM max(at) - min(at)) AS duration FROM h GROUP BY session_id),
        tot AS (SELECT count(*) AS views, count(*) FILTER (WHERE new_session) AS sessions FROM h),
        ses AS (SELECT count(*) AS uniques, count(*) FILTER (WHERE views = 1) AS bounced, COALESCE(avg(duration), 0) AS average FROM s)
        INSERT INTO analytics.daily_stats (day, views, sessions, uniques, bounce_rate, avg_session_sec, pages, sources, devices, regions, funnel, hourly_views, hourly_sessions, rolled_at)
        SELECT $1, tot.views::int, tot.sessions::int, ses.uniques::int,
               CASE WHEN ses.uniques = 0 THEN 0 ELSE round(ses.bounced::numeric / ses.uniques * 100, 1) END,
               round(ses.average)::int,
               COALESCE((SELECT jsonb_object_agg(page, c) FROM (SELECT page, count(*) AS c FROM h GROUP BY page) x), '{}'::jsonb),
               COALESCE((SELECT jsonb_object_agg(source, c) FROM (SELECT source, count(*) AS c FROM h WHERE new_session GROUP BY source) x), '{}'::jsonb),
               COALESCE((SELECT jsonb_object_agg(device, c) FROM (SELECT device, count(*) AS c FROM h WHERE new_session GROUP BY device) x), '{}'::jsonb),
               COALESCE((SELECT jsonb_object_agg(region, c) FROM (SELECT region, count(*) AS c FROM h WHERE new_session GROUP BY region) x), '{}'::jsonb),
               COALESCE((SELECT jsonb_object_agg(step, c) FROM (SELECT step, count(*) AS c FROM h GROUP BY step) x), '{}'::jsonb),
               ARRAY(SELECT COALESCE(v.c, 0)::int FROM generate_series(0, 23) g LEFT JOIN (SELECT hr, count(*) AS c FROM h GROUP BY hr) v ON v.hr = g ORDER BY g),
               ARRAY(SELECT COALESCE(v.c, 0)::int FROM generate_series(0, 23) g LEFT JOIN (SELECT hr, count(*) AS c FROM h WHERE new_session GROUP BY hr) v ON v.hr = g ORDER BY g),
               now()
        FROM tot, ses
        WHERE tot.views > 0
        ON CONFLICT (day) DO UPDATE SET
            views = EXCLUDED.views, sessions = EXCLUDED.sessions, uniques = EXCLUDED.uniques, bounce_rate = EXCLUDED.bounce_rate,
            avg_session_sec = EXCLUDED.avg_session_sec, pages = EXCLUDED.pages, sources = EXCLUDED.sources, devices = EXCLUDED.devices,
            regions = EXCLUDED.regions, funnel = EXCLUDED.funnel, hourly_views = EXCLUDED.hourly_views, hourly_sessions = EXCLUDED.hourly_sessions,
            rolled_at = EXCLUDED.rolled_at
        """;

    /// <summary>Rolls up yesterday and the two days before it, then drops the <c>analytics</c> cache tag; the days redone (0 when another instance holds the lock).</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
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
            var yesterday = clock.Today.AddDays(-1);
            for (var i = 0; i < RedoDays; i++)
            {
                await RollupDayAsync(connection, yesterday.AddDays(-i), cancellationToken);
            }

            await cache.RemoveByTagAsync("analytics", cancellationToken);
            LogDone(logger, yesterday);
            return RedoDays;
        }
        finally
        {
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
            unlock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            await unlock.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    /// <summary>Rolls up one Kuwait day (idempotent) and drops the <c>analytics</c> cache tag.</summary>
    public async Task RollupDayAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RollupDayAsync(connection, day, cancellationToken);
        await cache.RemoveByTagAsync("analytics", cancellationToken);
    }

    private static async Task RollupDayAsync(NpgsqlConnection connection, DateOnly day, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(Statement, connection);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = day });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = KuwaitDays.StartOf(day) });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = KuwaitDays.EndOf(day) });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Analytics rollup done up to {Day}")]
    private static partial void LogDone(ILogger logger, DateOnly day);
}
