using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetReadyToSchedule;

/// <summary>
/// The active orders that wait for a job: at stage 3 with no live delivery job (kind <c>delivery</c>) or at stage 4 with no live installation job (kind <c>installation</c>), by due date. A failed job does not hold the
/// slot. Cached 5 minutes; evicted by order, job and customer changes (tags <c>orders</c>, <c>jobs</c>, <c>customers</c>).
/// </summary>
public sealed record GetReadyToScheduleQuery : ICachedQuery<IReadOnlyList<ReadyToScheduleRow>>
{
    public string CacheKey => CacheKeys.For("operations", "jobs:ready");

    public IReadOnlyCollection<string> Tags => ["orders", "jobs", "customers"];

    public TimeSpan? Duration => null;
}
