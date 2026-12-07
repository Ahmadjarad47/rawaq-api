using System.Globalization;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Analytics;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>The hit script (R5): one round trip that counts the hit, tracks the session and the active set, and appends the hit to the stream.</summary>
public sealed class RedisAnalyticsLiveState(IConnectionMultiplexer redis, IOptions<AnalyticsOptions> options) : IAnalyticsLiveState
{
    public const int SessionSeconds = 1800;
    public const int DaySeconds = 3 * 24 * 3600;

    public async Task<bool> RecordAsync(HitRecord hit, CancellationToken cancellationToken)
    {
        RedisKey[] keys =
        [
            AnalyticsRedisKeys.Day(hit.Day, "views"),
            AnalyticsRedisKeys.Day(hit.Day, "sessions"),
            AnalyticsRedisKeys.Day(hit.Day, "pages"),
            AnalyticsRedisKeys.Day(hit.Day, "sources"),
            AnalyticsRedisKeys.Day(hit.Day, "devices"),
            AnalyticsRedisKeys.Day(hit.Day, "regions"),
            AnalyticsRedisKeys.Day(hit.Day, "funnel"),
            AnalyticsRedisKeys.Day(hit.Day, "hourly"),
            AnalyticsRedisKeys.Day(hit.Day, "uv"),
            AnalyticsRedisKeys.Session(hit.SessionId),
            AnalyticsRedisKeys.Active,
            AnalyticsRedisKeys.Stream,
        ];
        RedisValue[] values =
        [
            hit.At.ToUnixTimeMilliseconds(),
            SessionSeconds,
            DaySeconds,
            hit.SessionId,
            hit.Page,
            hit.Source,
            hit.Device,
            hit.Region,
            hit.Step,
            hit.Hour.ToString("00", CultureInfo.InvariantCulture),
            hit.Id.ToString(),
            options.Value.StreamMaxLen,
        ];

        var result = await AnalyticsScripts.Hit.RunAsync(redis.GetDatabase(), keys, values);
        return (int)result == 1;
    }
}
