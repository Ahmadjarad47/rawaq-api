using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Boms.Common;

/// <summary>
/// Costs a BOM from the stock items the <see cref="IStockItemReader"/> knows (spec 03 section 4): line cost = qty x (1 + waste / 100) x unit cost
/// (to three decimals), material cost = the sum of the lines. Without the inventory part nothing is costed (<c>costAvailable: false</c>).
/// </summary>
internal sealed class BomCosting(IApplicationDbContext db, IStockItemReader stock)
{
    public bool Available => stock.IsAvailable;

    /// <summary>The stock items of the given ids that exist, by id (empty when the reader is not available).</summary>
    public async Task<IReadOnlyDictionary<Guid, StockItemInfo>> ItemsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (!stock.IsAvailable || ids.Count == 0)
        {
            return new Dictionary<Guid, StockItemInfo>();
        }

        return (await stock.GetAsync(ids, cancellationToken)).ToDictionary(i => i.Id);
    }

    public BomResponse ToResponse(Bom bom, IReadOnlyDictionary<Guid, StockItemInfo> items)
    {
        var lines = bom.Lines.OrderBy(l => l.LineNo).Select(l => ToLine(l, items)).ToList();
        decimal? material = stock.IsAvailable ? lines.Sum(l => l.LineCost ?? 0m) : null;
        return new BomResponse(bom.ProductId, lines, bom.ProcessMinutes, bom.ProcessMinutes.Total, material, stock.IsAvailable, bom.Version);
    }

    /// <summary>The material cost of every BOM by product id; empty when the cost is not available.</summary>
    public async Task<IReadOnlyDictionary<Guid, decimal>> MaterialCostsAsync(CancellationToken cancellationToken)
    {
        if (!stock.IsAvailable)
        {
            return new Dictionary<Guid, decimal>();
        }

        var lines = await db.Set<BomLine>().AsNoTracking()
            .Select(l => new { l.ProductId, l.StockItemId, l.QtyPerDoor, l.WastePct })
            .ToListAsync(cancellationToken);
        var items = await ItemsAsync([.. lines.Select(l => l.StockItemId).Distinct()], cancellationToken);

        var costs = (await db.Boms.AsNoTracking().Select(b => b.Id).ToListAsync(cancellationToken)).ToDictionary(id => id, _ => 0m);
        foreach (var line in lines)
        {
            if (items.TryGetValue(line.StockItemId, out var item) && costs.ContainsKey(line.ProductId))
            {
                costs[line.ProductId] += LineCost(line.QtyPerDoor, line.WastePct, item.Cost);
            }
        }

        return costs;
    }

    public static decimal LineCost(decimal qtyPerDoor, decimal wastePct, decimal unitCost) =>
        decimal.Round(decimal.Round(qtyPerDoor * (1 + wastePct / 100m), 4) * unitCost, 3);

    private static BomLineResponse ToLine(BomLine line, IReadOnlyDictionary<Guid, StockItemInfo> items)
    {
        items.TryGetValue(line.StockItemId, out var item);
        return new BomLineResponse(
            line.LineNo,
            line.StockItemId,
            item?.Name,
            item?.Unit,
            line.QtyPerDoor,
            line.WastePct,
            line.QtyWithWaste,
            item?.Cost,
            item is null ? null : LineCost(line.QtyPerDoor, line.WastePct, item.Cost));
    }
}
