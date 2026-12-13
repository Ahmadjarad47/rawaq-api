using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamPerformance;

/// <summary>
/// The team performance report (spec 24): <c>From</c> to <c>To</c> (Kuwait days, the endpoint fills the month so far when none is given), <c>Kind</c> (delivery, installation or empty), whether the caller may see the commission,
/// and <c>Today</c> (from the clock, part of the key while the period reaches today). Cached 10 minutes under the tags of everything it reads.
/// </summary>
public sealed record GetTeamPerformanceQuery(DateOnly From, DateOnly To, string? Kind, bool CommissionVisible, DateOnly Today) : ICachedQuery<TeamPerformanceResponse>
{
    public string CacheKey => CacheKeys.For(
        "insights",
        "teams",
        ("from", From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("to", To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("kind", Kind?.Trim().ToLowerInvariant()),
        ("commission", CommissionVisible),
        ("today", To >= Today ? Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null));

    public IReadOnlyCollection<string> Tags => ["jobs", "teams", "settings", "service-tickets", "door-units", "reviews"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
