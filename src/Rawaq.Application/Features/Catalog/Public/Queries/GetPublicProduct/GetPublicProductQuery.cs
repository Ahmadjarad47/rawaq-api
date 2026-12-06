using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Public.Common;

namespace Rawaq.Application.Features.Catalog.Public.Queries.GetPublicProduct;

/// <summary>One active product by id or slug; an inactive or unknown one is a 404 (never cached). Cached an hour (tag <c>public-catalog</c>).</summary>
public sealed record GetPublicProductQuery(string IdOrSlug) : ICachedQuery<PublicProduct>
{
    public string CacheKey => CacheKeys.For("catalog", "public-one", ("key", IdOrSlug.Trim().ToLowerInvariant()));

    public IReadOnlyCollection<string> Tags => ["public-catalog"];

    public TimeSpan? Duration => TimeSpan.FromHours(1);
}
