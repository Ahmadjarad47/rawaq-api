using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>Source <c>inspections</c> for an order delete (spec 06 R15): the inspections of the order (index <c>ix_inspections_order_date</c>). They are never deleted, so an inspected order stays.</summary>
internal sealed class InspectionsPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "inspections";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Inspections.CountAsync(i => i.OrderId == id, cancellationToken);
    }
}
