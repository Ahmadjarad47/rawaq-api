using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>Source <c>door-units</c> for an order delete (spec 19 section 2.5): the door units of the order (index <c>ix_door_units_order</c>).</summary>
internal sealed class DoorUnitsPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "door-units";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.DoorUnits.CountAsync(u => u.OrderId == id, cancellationToken);
    }
}
