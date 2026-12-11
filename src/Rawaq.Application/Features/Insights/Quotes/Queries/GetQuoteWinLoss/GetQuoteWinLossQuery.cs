using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Quotes.Common;

namespace Rawaq.Application.Features.Insights.Quotes.Queries.GetQuoteWinLoss;

/// <summary>
/// Spec 22 R14: the win/loss report of the quotes created from <c>From</c> to <c>To</c> (Kuwait days, at most 731 days; the endpoint fills the last six months when they are missing).
/// <c>Today</c> is the business day, for the expired count. Cached 10 minutes under <c>quotes</c>, <c>reports</c> and <c>master-data</c> (the reason names).
/// </summary>
public sealed record GetQuoteWinLossQuery(DateOnly From, DateOnly To, DateOnly Today) : ICachedQuery<WinLossResponse>
{
    public string CacheKey => CacheKeys.For(
        "insights",
        "quotes-win-loss",
        ("from", From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("to", To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("today", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    public IReadOnlyCollection<string> Tags => ["quotes", "reports", "master-data"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
