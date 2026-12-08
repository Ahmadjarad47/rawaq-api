using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Profit.Common;

namespace Rawaq.Application.Features.Insights.Profit.Queries.GetProfit;

/// <summary>
/// R7 to R9: the profit of a <c>Period</c> (<c>month</c>, <c>d30</c>, <c>year</c>, <c>all</c>; <c>month</c> by default) on the order date, with the best <c>CustomerLimit</c> customers (1 to 50, 8 by default).
/// Spec 11 adds an explicit range: <c>From</c> and <c>To</c> together (inclusive, up to 731 days) replace the period (<c>custom</c>).
/// Cached 2 minutes under <c>reports</c>, <c>orders</c>, <c>master-data</c>, <c>products</c> and <c>cost-profiles</c>; <c>Today</c> is in the key.
/// </summary>
public sealed record GetProfitQuery(string? Period, int? CustomerLimit, DateOnly Today, DateOnly? From = null, DateOnly? To = null) : ICachedQuery<ProfitResponse>
{
    public const int DefaultCustomerLimit = 8;
    public const int MaxCustomerLimit = 50;

    public bool IsRange => From is not null || To is not null;

    public string PeriodKey => IsRange ? ProfitPeriods.Custom : Period ?? ProfitPeriods.Month;

    public int Limit => CustomerLimit ?? DefaultCustomerLimit;

    public string CacheKey => CacheKeys.For(
        "insights",
        "profit:" + Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ("period", PeriodKey),
        ("limit", Limit),
        ("from", From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("to", To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    public IReadOnlyCollection<string> Tags => ["reports", "orders", "master-data", "products", "cost-profiles"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(2);
}
