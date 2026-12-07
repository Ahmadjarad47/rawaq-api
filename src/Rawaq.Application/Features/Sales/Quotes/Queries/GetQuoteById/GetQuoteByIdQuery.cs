using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteById;

/// <summary>One quote with its lines and accessories (cached by id for 10 minutes, tags <c>quotes</c> and <c>quotes:{id}</c>).</summary>
public sealed record GetQuoteByIdQuery(Guid Id) : ICachedQuery<QuoteResponse>
{
    public string CacheKey => CacheKeys.For("sales", "quotes", ("id", Id));

    public IReadOnlyCollection<string> Tags => ["quotes", $"quotes:{Id}"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
