using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteCounts;

/// <summary>
/// The tab counters and the open value of the quotes, plus the follow-up counters of spec 22 (due, expiring, expired) on the business day <paramref name="Today"/>
/// (one GROUP BY each; cached 5 minutes per day, tags <c>quotes</c> and <c>master-data</c> for the expiring window of the settings).
/// </summary>
public sealed record GetQuoteCountsQuery(DateOnly Today) : ICachedQuery<QuoteCountsResponse>
{
    public string CacheKey => CacheKeys.For("sales", "quotes-counts", ("today", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    public IReadOnlyCollection<string> Tags => ["quotes", "master-data"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(5);
}
