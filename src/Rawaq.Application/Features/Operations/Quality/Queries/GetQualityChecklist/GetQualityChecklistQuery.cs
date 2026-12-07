using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Quality.Common;

namespace Rawaq.Application.Features.Operations.Quality.Queries.GetQualityChecklist;

/// <summary>
/// R7: the check items of the inspection form for an order: the active items of the master data that apply to every door, or to a door type or material among the products of the order, in the
/// lookup order. Cached 5 minutes; evicted by master data, the order and catalog changes (tags <c>master-data</c>, <c>orders:{id}</c>, <c>public-catalog</c>).
/// </summary>
public sealed record GetQualityChecklistQuery(Guid? OrderId) : ICachedQuery<IReadOnlyList<ChecklistItemResponse>>
{
    public string CacheKey => CacheKeys.For("operations", "quality:checklist", ("order", OrderId));

    public IReadOnlyCollection<string> Tags => ["master-data", "orders:" + OrderId, "public-catalog"];

    public TimeSpan? Duration => null;
}
