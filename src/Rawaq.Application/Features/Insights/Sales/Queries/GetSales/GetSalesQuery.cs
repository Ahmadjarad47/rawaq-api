using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Sales.Common;

namespace Rawaq.Application.Features.Insights.Sales.Queries.GetSales;

/// <summary>
/// Spec 11 section 5 (added to part 09): the sales and collections of any period <c>From</c>..<c>To</c> (inclusive, up to 731 days) grouped by
/// <c>day</c> (up to 92 days), <c>week</c> (Sunday), <c>month</c> (default), <c>door-type</c>, <c>product</c> or <c>customer</c> (the best <c>Limit</c>, 1 to 50, 10 by default).
/// Cached 2 minutes under <c>reports</c>, <c>orders</c>, <c>products</c>, <c>customers</c> and <c>master-data</c>.
/// </summary>
public sealed record GetSalesQuery(DateOnly From, DateOnly To, string? GroupBy, int? Limit) : ICachedQuery<SalesResponse>
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 50;

    public string Group => GroupBy ?? SalesGroups.Month;

    public int RowLimit => Limit ?? DefaultLimit;

    public string CacheKey => CacheKeys.For(
        "insights",
        "sales",
        ("from", From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("to", To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("group", Group),
        ("limit", RowLimit));

    public IReadOnlyCollection<string> Tags => ["reports", "orders", "products", "customers", "master-data"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(2);
}
