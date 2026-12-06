using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Boms.Common;

namespace Rawaq.Application.Features.Catalog.Boms.Queries.GetBoms;

/// <summary>One row per product that has a BOM. Cached 5 minutes; evicted by BOM, product and stock changes (tags <c>boms</c>, <c>products</c>, <c>stock</c>).</summary>
public sealed record GetBomsQuery : ICachedQuery<IReadOnlyList<BomSummary>>
{
    public string CacheKey => CacheKeys.For("catalog", "boms");

    public IReadOnlyCollection<string> Tags => ["boms", "products", "stock"];

    public TimeSpan? Duration => null;
}
