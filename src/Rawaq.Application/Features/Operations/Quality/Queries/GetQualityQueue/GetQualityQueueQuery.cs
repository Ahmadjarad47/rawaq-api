using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Quality.Common;

namespace Rawaq.Application.Features.Operations.Quality.Queries.GetQualityQueue;

/// <summary>The active orders at stage 2 by due date, with their reject count. Cached 5 minutes; evicted by order, customer and inspection changes (tags <c>orders</c>, <c>customers</c>, <c>inspections</c>).</summary>
public sealed record GetQualityQueueQuery : ICachedQuery<IReadOnlyList<QualityQueueRow>>
{
    public string CacheKey => CacheKeys.For("operations", "quality:queue");

    public IReadOnlyCollection<string> Tags => ["orders", "customers", "inspections"];

    public TimeSpan? Duration => null;
}
