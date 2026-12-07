using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetReadyToSchedule;

internal sealed class GetReadyToScheduleQueryHandler(IApplicationDbContext db) : IQueryHandler<GetReadyToScheduleQuery, IReadOnlyList<ReadyToScheduleRow>>
{
    public async ValueTask<Result<IReadOnlyList<ReadyToScheduleRow>>> Handle(GetReadyToScheduleQuery query, CancellationToken cancellationToken)
    {
        var delivery = await ForKindAsync(TeamKind.Delivery, cancellationToken);
        var installation = await ForKindAsync(TeamKind.Installation, cancellationToken);
        return Result.Success<IReadOnlyList<ReadyToScheduleRow>>([.. delivery.Concat(installation).OrderBy(r => r.DueDate).ThenBy(r => r.OrderNo, StringComparer.Ordinal)]);
    }

    /// <summary>The orders at the stage the kind is scheduled at that have no live (not failed) job of that kind: an anti-join on <c>ix_jobs_order_kind_status</c>.</summary>
    private async Task<List<ReadyToScheduleRow>> ForKindAsync(TeamKind kind, CancellationToken cancellationToken)
    {
        var stage = JobRules.ScheduleStage(kind);
        return await (from o in db.Orders.AsNoTracking()
                      where (o.Status == OrderStatus.Pending || o.Status == OrderStatus.InProgress) && o.Stage == stage
                      where !db.Jobs.Any(j => j.OrderId == o.Id && j.Kind == kind && j.Status != JobStatus.Failed)
                      join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                      select new ReadyToScheduleRow(o.Id, o.No, c.Name, o.Site, o.DueDate, o.Stage, kind))
            .ToListAsync(cancellationToken);
    }
}
