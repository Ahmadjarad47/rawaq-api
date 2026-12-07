using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteCounts;

/// <summary>The tab counters and the open value of the quotes (one GROUP BY; cached 5 minutes, tag <c>quotes</c>).</summary>
public sealed record GetQuoteCountsQuery : ICachedQuery<QuoteCountsResponse>
{
    public string CacheKey => CacheKeys.For("sales", "quotes-counts");

    public IReadOnlyCollection<string> Tags => ["quotes"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(5);
}
