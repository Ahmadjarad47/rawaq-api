using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Dashboard.Common;

namespace Rawaq.Application.Features.Insights.Dashboard.Queries.GetDashboard;

/// <summary>The dashboard summary as of <c>Today</c> (Kuwait, from the clock). Cached 60 seconds under <c>reports</c>, <c>orders</c> and <c>stock</c>; the date is in the key so "today" never goes stale after midnight.</summary>
public sealed record GetDashboardQuery(DateOnly Today) : ICachedQuery<DashboardResponse>
{
    public string CacheKey => CacheKeys.For("insights", "dashboard:" + Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public IReadOnlyCollection<string> Tags => ["reports", "orders", "stock", "master-data"];

    public TimeSpan? Duration => TimeSpan.FromSeconds(60);
}
