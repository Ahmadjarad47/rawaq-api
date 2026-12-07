using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Analytics.Daily.Common;

namespace Rawaq.Application.Features.Analytics.Daily.Queries.GetDailyStats;

/// <summary>The rolled-up days from <c>From</c> to <c>To</c> inclusive (at most 400 days), oldest first. Cached 10 minutes under <c>analytics</c> and <c>reports</c>; the nightly rollup drops <c>analytics</c>.</summary>
public sealed record GetDailyStatsQuery(DateOnly From, DateOnly To) : ICachedQuery<IReadOnlyList<DailyStatsResponse>>
{
    public const int MaxDays = 400;

    public string CacheKey => CacheKeys.For("analytics", "daily",
        ("from", From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("to", To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    public IReadOnlyCollection<string> Tags => ["analytics", "reports"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
