using System.Globalization;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// Builds the <c>snapshot</c> (R14: one atomic Lua call) and the <c>pulse</c> numbers from Redis. A snapshot is reused for a second by every connection of the
/// instance (a storm of reconnects after a deployment costs one script run); the hits after the position it reports are still delivered by the broker.
/// </summary>
public sealed class AnalyticsSnapshotService(IConnectionMultiplexer redis, IClock clock, IOptions<AnalyticsOptions> options) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private AnalyticsSnapshot? _cached;
    private long _cachedAtTicks;

    public async Task<AnalyticsSnapshot> GetAsync(CancellationToken cancellationToken)
    {
        var reuse = options.Value.SnapshotCacheMilliseconds;
        if (reuse > 0 && _cached is { } fresh && Environment.TickCount64 - Interlocked.Read(ref _cachedAtTicks) < reuse)
        {
            return fresh;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (reuse > 0 && _cached is { } again && Environment.TickCount64 - Interlocked.Read(ref _cachedAtTicks) < reuse)
            {
                return again;
            }

            var built = await BuildAsync();
            _cached = built;
            Interlocked.Exchange(ref _cachedAtTicks, Environment.TickCount64);
            return built;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The numbers of the <c>pulse</c> event (R11): active sessions in the last 5 minutes and the gauges of the day.</summary>
    public async Task<string> PulseAsync()
    {
        var now = clock.UtcNow;
        var ms = now.ToUnixTimeMilliseconds();
        var day = KuwaitTime.DayOf(now);
        var db = redis.GetDatabase();
        var batch = db.CreateBatch();
        var trim = batch.SortedSetRemoveRangeByScoreAsync(AnalyticsRedisKeys.Active, double.NegativeInfinity, ms - AnalyticsContract.ActiveWindowMilliseconds);
        var count = batch.SortedSetLengthAsync(AnalyticsRedisKeys.Active);
        var gauges = batch.HashGetAsync(AnalyticsRedisKeys.Day(day, "sessions"), ["n", "bounced", "durSum"]);
        batch.Execute();
        await Task.WhenAll(trim, count, gauges);

        var values = gauges.Result;
        var sessions = (int)Math.Round(Number(values[0]));
        var (avg, bounce) = AnalyticsSnapshotJson.Gauges(sessions, (int)Math.Round(Number(values[1])), Number(values[2]));
        return AnalyticsSnapshotJson.PulseJson(ms, (int)count.Result, avg, bounce);
    }

    private async Task<AnalyticsSnapshot> BuildAsync()
    {
        var now = clock.UtcNow;
        var ms = now.ToUnixTimeMilliseconds();
        var day = KuwaitTime.DayOf(now);
        RedisKey[] keys =
        [
            AnalyticsRedisKeys.Day(day, "views"),
            AnalyticsRedisKeys.Day(day, "sessions"),
            AnalyticsRedisKeys.Day(day, "pages"),
            AnalyticsRedisKeys.Day(day, "sources"),
            AnalyticsRedisKeys.Day(day, "devices"),
            AnalyticsRedisKeys.Day(day, "regions"),
            AnalyticsRedisKeys.Day(day, "funnel"),
            AnalyticsRedisKeys.Day(day, "hourly"),
            AnalyticsRedisKeys.Active,
            AnalyticsRedisKeys.ActiveHistory,
            AnalyticsRedisKeys.Stream,
        ];
        RedisValue[] values =
        [
            ms,
            AnalyticsContract.ActiveWindowMilliseconds,
            AnalyticsContract.LiveBuckets * AnalyticsContract.BucketMilliseconds,
            AnalyticsContract.FeedMax,
            options.Value.StreamMaxLen,
            AnalyticsContract.BucketMilliseconds,
        ];

        var result = await AnalyticsScripts.Snapshot.RunAsync(redis.GetDatabase(), keys, values);
        return AnalyticsSnapshotJson.Build(result, ms, day);
    }

    public void Dispose() => _gate.Dispose();

    private static double Number(RedisValue value) =>
        value.IsNullOrEmpty ? 0 : double.Parse((string)value!, CultureInfo.InvariantCulture);
}
