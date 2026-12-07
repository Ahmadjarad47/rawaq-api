using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Boms.Common;

namespace Rawaq.Application.Features.Catalog.Boms.Queries.GetBoms;

/// <summary>
/// One row per product that has a BOM. <c>Include</c> is empty (headers only) or <c>lines</c>: every BOM comes with its lines, names, units and costs in the same single answer, so the front end does not
/// fetch each BOM one by one. Cached 5 minutes; evicted by BOM, product and stock changes (tags <c>boms</c>, <c>products</c>, <c>stock</c>).
/// </summary>
public sealed record GetBomsQuery(string? Include = null) : ICachedQuery<IReadOnlyList<BomSummary>>
{
    public const string LinesInclude = "lines";

    public bool IncludeLines => string.Equals(Include, LinesInclude, StringComparison.Ordinal);

    public string CacheKey => CacheKeys.For("catalog", "boms", ("lines", IncludeLines));

    public IReadOnlyCollection<string> Tags => ["boms", "products", "stock"];

    public TimeSpan? Duration => null;
}
