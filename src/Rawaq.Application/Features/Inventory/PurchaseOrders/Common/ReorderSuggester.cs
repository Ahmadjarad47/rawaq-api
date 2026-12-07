using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>
/// R18: the reorder suggestions. Each active item at or below its minimum needs <c>max(2 x min - qty, 0)</c> (the partial index <c>ix_stock_items_low</c>); with <c>includeBom</c> the
/// shortage of the active orders is added (their lines x the BOM lines, <c>qty x qtyPerDoor x (1 + waste / 100)</c>, only the lines of the order colour and those with no colour, less the balance) and the larger of the two wins per item. The quantity
/// already on order (draft and sent purchase orders, <c>ix_purchase_orders_open</c>) is taken off, the rest rounded up, a quantity of zero or less dropped, and the lines grouped by the
/// trimmed supplier (none gives an empty name) at the item's current cost. Four small indexed reads, nothing cached: the callers decide.
/// </summary>
internal sealed class ReorderSuggester(IApplicationDbContext db)
{
    public const string ReasonLow = "low";
    public const string ReasonBom = "bom";

    public async Task<IReadOnlyList<SupplierSuggestion>> ComputeAsync(bool includeBom, CancellationToken cancellationToken)
    {
        var needs = (await db.StockItems.AsNoTracking()
                .Where(i => i.Active && i.Qty <= i.MinQty)
                .Select(i => new { i.Id, i.Qty, i.MinQty })
                .ToListAsync(cancellationToken))
            .ToDictionary(i => i.Id, i => (Qty: StockRules.ReorderQty(i.Qty, i.MinQty), Reason: ReasonLow));

        if (includeBom)
        {
            await AddBomShortagesAsync(needs, cancellationToken);
        }

        if (needs.Count == 0)
        {
            return [];
        }

        var ids = needs.Keys.ToList();
        var onOrder = await (from l in db.Set<PoLine>().AsNoTracking()
                             join p in db.PurchaseOrders.AsNoTracking() on l.PoId equals p.Id
                             where (p.Status == PurchaseOrderStatus.Draft || p.Status == PurchaseOrderStatus.Sent) && ids.Contains(l.ItemId)
                             group l by l.ItemId into g
                             select new { ItemId = g.Key, Qty = g.Sum(l => l.Qty) })
            .ToDictionaryAsync(g => g.ItemId, g => g.Qty, cancellationToken);
        var items = await db.StockItems.AsNoTracking().Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken);

        var lines = new List<(string Supplier, SuggestionLine Line)>();
        foreach (var item in items)
        {
            var (need, reason) = needs[item.Id];
            var qty = Math.Ceiling(need - onOrder.GetValueOrDefault(item.Id));
            if (qty > 0)
            {
                lines.Add((item.Supplier?.Trim() ?? string.Empty, new SuggestionLine(item.Id, item.Name, item.Unit, qty, item.Cost, reason)));
            }
        }

        return
        [
            .. lines.GroupBy(l => l.Supplier, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g =>
                {
                    var supplierLines = g.Select(l => l.Line).OrderBy(l => l.ItemName, StringComparer.Ordinal).ThenBy(l => l.ItemId).ToList();
                    return new SupplierSuggestion(g.Key, supplierLines, supplierLines.Sum(l => StockItemResponse.ValueOf(l.Qty, l.UnitCost)));
                }),
        ];
    }

    /// <summary>The demand of the pending and in-progress orders on every material, less the balance; an item keeps the larger of its two needs (the front end <c>mergeShortages</c>).</summary>
    private async Task AddBomShortagesAsync(Dictionary<Guid, (decimal Qty, string Reason)> needs, CancellationToken cancellationToken)
    {
        // Part 12: grouped in SQL by (item, product, line colour, order colour); the colour weight is applied to those few groups in memory. A line with no colour counts in full;
        // a colour line counts in full for the order's colour, not at all for another colour, and for an order with no colour is spread over the product's colours (1 / colour count).
        var groups = await (from oi in db.Set<OrderItem>().AsNoTracking()
                            join o in db.Orders.AsNoTracking() on oi.OrderId equals o.Id
                            where o.Status == OrderStatus.Pending || o.Status == OrderStatus.InProgress
                            join bl in db.Set<BomLine>().AsNoTracking() on oi.ProductId equals bl.ProductId
                            group new { oi.Qty, bl.QtyPerDoor, bl.WastePct } by new { bl.StockItemId, bl.ProductId, LineColor = bl.Color, OrderColor = oi.Color } into g
                            select new { g.Key.StockItemId, g.Key.ProductId, g.Key.LineColor, g.Key.OrderColor, Required = g.Sum(x => x.Qty * x.QtyPerDoor * (1 + x.WastePct / 100m)) })
            .ToListAsync(cancellationToken);
        var colorCounts = groups.Count == 0
            ? []
            : await db.Set<ProductColor>().AsNoTracking().GroupBy(c => c.ProductId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N, cancellationToken);
        var required = groups
            .GroupBy(g => g.StockItemId)
            .Select(g => new
            {
                ItemId = g.Key,
                Required = g.Sum(x => x.Required * (x.LineColor is null ? 1m
                    : x.OrderColor is null ? 1m / Math.Max(colorCounts.GetValueOrDefault(x.ProductId), 1)
                    : x.LineColor == x.OrderColor ? 1m : 0m)),
            })
            .ToList();
        if (required.Count == 0)
        {
            return;
        }

        var ids = required.Select(r => r.ItemId).ToList();
        var onHand = await db.StockItems.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.Qty }).ToDictionaryAsync(i => i.Id, i => i.Qty, cancellationToken);
        foreach (var r in required)
        {
            var shortage = Math.Max(r.Required - onHand.GetValueOrDefault(r.ItemId), 0m);
            if (shortage > 0 && (!needs.TryGetValue(r.ItemId, out var current) || shortage > current.Qty))
            {
                needs[r.ItemId] = (shortage, ReasonBom);
            }
        }
    }
}
