using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Revenue.Common;

namespace Rawaq.Application.Features.Insights.Revenue.Queries.GetMonthlyRevenue;

/// <summary>
/// R5: the last <c>Months</c> (1 to 36, 12 by default) ending with the month <c>End</c> (<c>YYYY-MM</c>, the current Kuwait month by default). Cached 5 minutes under
/// <c>reports</c> and <c>orders</c>; <c>Today</c> (Kuwait, from the clock) is in the key so the default month rolls over after midnight.
/// </summary>
public sealed record GetMonthlyRevenueQuery(int? Months, string? End, DateOnly Today) : ICachedQuery<IReadOnlyList<MonthPoint>>
{
    public const int DefaultMonths = 12;
    public const int MaxMonths = 36;

    public int Count => Months ?? DefaultMonths;

    public string EndMonth => End ?? Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public string CacheKey => CacheKeys.For("insights", "monthly", ("end", EndMonth), ("months", Count));

    public IReadOnlyCollection<string> Tags => ["reports", "orders"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(5);
}
