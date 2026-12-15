using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Public.Common;

namespace Rawaq.Application.Features.Catalog.Public.Queries.GetPublicProducts;

/// <summary>The active products, optionally of one type and/or family, ordered by type, family, price. Cached an hour (tag <c>public-catalog</c>).</summary>
public sealed record GetPublicProductsQuery(string? Type, string? Family) : ICachedQuery<IReadOnlyList<PublicProductListItem>>
{
    public string CacheKey => CacheKeys.For("catalog", "public", ("type", Type?.Trim()), ("family", Family?.Trim()));

    public IReadOnlyCollection<string> Tags => ["public-catalog"];

    public TimeSpan? Duration => TimeSpan.FromHours(1);
}
