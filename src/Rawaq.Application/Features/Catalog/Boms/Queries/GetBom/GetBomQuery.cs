using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Boms.Common;

namespace Rawaq.Application.Features.Catalog.Boms.Queries.GetBom;

/// <summary>The BOM of one product (404 when it has none). Cached 5 minutes (tags <c>boms:{productId}</c>, <c>products</c>, <c>stock</c>).</summary>
public sealed record GetBomQuery(Guid ProductId) : ICachedQuery<BomResponse>
{
    public string CacheKey => CacheKeys.For("catalog", "bom", ("id", ProductId));

    public IReadOnlyCollection<string> Tags => [$"boms:{ProductId}", "products", "stock"];

    public TimeSpan? Duration => null;
}
