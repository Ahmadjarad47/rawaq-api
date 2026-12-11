using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Inventory;

namespace Rawaq.Infrastructure.Inventory;

/// <summary>
/// Part 07 topics and tags (spec 07 section 2). A stock item gives <c>stock</c> and <c>stock:{id}</c> plus the lists that read its cost or level: <c>boms</c>, <c>cost-profiles</c> (the
/// material cost), <c>eta</c> (the material levels) and <c>reports</c>. A move is one ledger row, one event: <c>stock-moves</c> and <c>stock-moves:{itemId}</c> (the item's history).
/// A cost change (part 23) is one price-history row: <c>cost-changes</c> (accounting.view) on the item's id, so the margin page refreshes by itself. A voucher and a purchase order are roots; their lines are child rows that touch the root (<c>Touch</c>), so they are not mapped.
/// </summary>
public sealed class InventoryChangeMap : ChangeMap
{
    public InventoryChangeMap()
    {
        Map<StockItem>("stock", e => e.Id, _ => ["boms", "cost-profiles", "eta", "reports"]);
        Map<StockMove>("stock-moves", e => e.Id, m => ["stock-moves:" + m.ItemId]);
        Map<Voucher>("vouchers", e => e.Id);
        Map<PurchaseOrder>("purchase-orders", e => e.Id);
        Map<CostChange>("cost-changes", e => e.StockItemId);
    }
}
