using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Quality.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Quality.Queries.GetQualityQueue;

internal sealed class GetQualityQueueQueryHandler(IApplicationDbContext db) : IQueryHandler<GetQualityQueueQuery, IReadOnlyList<QualityQueueRow>>
{
    public async ValueTask<Result<IReadOnlyList<QualityQueueRow>>> Handle(GetQualityQueueQuery query, CancellationToken cancellationToken)
    {
        // One query: the active orders at the quality stage with the number of rejects counted on ix_inspections_order_date.
        var rows = await (from o in db.Orders.AsNoTracking()
                          where (o.Status == OrderStatus.Pending || o.Status == OrderStatus.InProgress) && o.Stage == InspectionRules.QualityStage
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          orderby o.DueDate, o.No
                          select new QualityQueueRow(
                              o.Id, o.No, c.Name, o.DoorCount, o.DueDate, db.Inspections.Count(i => i.OrderId == o.Id && i.Outcome == InspectionOutcome.Reject)))
            .ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<QualityQueueRow>>(rows);
    }
}
