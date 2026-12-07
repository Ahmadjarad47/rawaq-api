using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>Source <c>vouchers</c> for an order delete (spec 06 R15): the vouchers of the order, whatever their status (index <c>ix_vouchers_order</c>).</summary>
internal sealed class VouchersPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "vouchers";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Vouchers.CountAsync(v => v.OrderId == id, cancellationToken);
    }
}
