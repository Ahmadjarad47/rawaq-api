using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>Reads one purchase order as the API shows it (the detail and the answer of every write): the root and its lines with the item names and units. Two small indexed reads, no tracking.</summary>
internal static class PoReader
{
    public static async Task<PoResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken)
    {
        var root = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (root is null)
        {
            return null;
        }

        var rows = await (from l in db.Set<PoLine>().AsNoTracking()
                          where l.PoId == id
                          join i in db.StockItems.AsNoTracking() on l.ItemId equals i.Id
                          orderby l.LineNo
                          select new { l.ItemId, i.Name, i.Unit, l.Qty, l.UnitCost })
            .ToListAsync(cancellationToken);
        var lines = rows.Select(r => new PoLineResponse(r.ItemId, r.Name, r.Unit, r.Qty, r.UnitCost, StockItemResponse.ValueOf(r.Qty, r.UnitCost))).ToList();

        return new PoResponse(
            root.Id, root.No, root.Supplier, root.PoDate, root.ExpectedDate, root.Status, root.Notes, root.Total, lines,
            root.SentAt, root.ReceivedAt, root.CancelledAt, root.CreatedAt, root.Version);
    }
}
