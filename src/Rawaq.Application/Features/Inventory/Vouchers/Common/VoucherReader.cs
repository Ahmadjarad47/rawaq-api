using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>
/// Reads one voucher as the API shows it (the detail and the answer of every write): the root with its order number and the lines with the item names, units and costs.
/// Three small indexed reads, no tracking, so it also sees what the caller just saved in the same transaction.
/// </summary>
internal static class VoucherReader
{
    public static async Task<VoucherResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken)
    {
        var root = await db.Vouchers.AsNoTracking().Where(v => v.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (root is null)
        {
            return null;
        }

        var orderNo = root.OrderId is { } orderId
            ? await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => o.No).FirstOrDefaultAsync(cancellationToken)
            : null;
        var rows = await (from l in db.Set<VoucherLine>().AsNoTracking()
                          where l.VoucherId == id
                          join i in db.StockItems.AsNoTracking() on l.ItemId equals i.Id
                          orderby l.LineNo
                          select new { l.ItemId, i.Name, i.Unit, i.Cost, l.Qty })
            .ToListAsync(cancellationToken);
        var lines = rows.Select(r => new VoucherLineResponse(r.ItemId, r.Name, r.Unit, r.Cost, r.Qty, StockItemResponse.ValueOf(r.Qty, r.Cost))).ToList();

        return new VoucherResponse(
            root.Id,
            root.No,
            root.OrderId,
            orderNo,
            root.VoucherDate,
            root.Status,
            root.Note,
            root.IssuedBy,
            root.IssuedAt,
            root.CancelledAt,
            lines,
            lines.Sum(l => l.Qty),
            lines.Sum(l => l.Value),
            root.CreatedAt,
            root.Version);
    }
}
