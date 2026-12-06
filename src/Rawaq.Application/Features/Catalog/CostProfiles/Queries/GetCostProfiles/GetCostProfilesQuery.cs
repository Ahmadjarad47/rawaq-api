using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.CostProfiles.Common;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Queries.GetCostProfiles;

/// <summary>Every product (optionally by active state) with its cost profile, if any. Cached 5 minutes; evicted by cost, product, BOM and stock changes.</summary>
public sealed record GetCostProfilesQuery(bool? Active) : ICachedQuery<IReadOnlyList<CostProfileRow>>
{
    public string CacheKey => CacheKeys.For("catalog", "cost-profiles", ("active", Active));

    public IReadOnlyCollection<string> Tags => ["cost-profiles", "products", "stock"];

    public TimeSpan? Duration => null;
}
