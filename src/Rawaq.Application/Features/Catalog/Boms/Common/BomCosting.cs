using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Boms.Common;

/// <summary>
/// Costs a BOM from the stock items (spec 03 section 4, with the real stock of part 07): line cost = qty x (1 + waste / 100) x unit cost (to three decimals, half away from zero as PostgreSQL
/// rounds, so the SQL sums and the in-memory lines agree), material cost = the sum of the lines. The cost of every BOM and the lines of all of them come from one SQL join each.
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

    /// <summary>The number of colours the product comes in (the weight of a colour-specific line is 1 / this).</summary>
    public Task<int> ColorCountAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Set<ProductColor>().AsNoTracking().CountAsync(c => c.ProductId == productId, cancellationToken);

    /// <summary>
    /// The BOM with its material cost as the average over the product's colours: a line with no colour weighs 1, a colour-specific line weighs 1 / <paramref name="colorCount"/>
    /// (part 12). <c>lineCost</c> of each line stays the full cost of that line for its own colour.
    /// </summary>
    public BomResponse ToResponse(Bom bom, IReadOnlyDictionary<Guid, StockItemInfo> items, int colorCount)
    {
        var lines = bom.Lines.OrderBy(l => l.LineNo).Select(l => ToLine(l, items)).ToList();
        decimal? material = stock.IsAvailable
            ? decimal.Round(lines.Sum(l => (l.LineCost ?? 0m) * (l.Color is null || colorCount <= 0 ? 1m : 1m / colorCount)), 3, MidpointRounding.AwayFromZero)
            : null;
        return new BomResponse(bom.ProductId, lines, bom.ProcessMinutes, bom.ProcessMinutes.Total, material, stock.IsAvailable, bom.Version);
    }

    /// <summary>
    /// The material cost of every BOM by product id (0 for a BOM without lines): one query, the lines joined to the stock items and summed in SQL
    /// (<c>round(round(qty x (1 + waste / 100), 4) x cost, 3)</c> per line, a colour-specific line weighted 1 / the product's colour count). Empty when the cost is not available.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, decimal>> MaterialCostsAsync(CancellationToken cancellationToken)
    {
        if (!stock.IsAvailable)
        {
            return new Dictionary<Guid, decimal>();
        }

        var rows = await db.Boms.AsNoTracking()
            .Select(b => new
            {
                b.Id,
                Colors = db.Set<ProductColor>().Count(c => c.ProductId == b.Id),
                Cost = (from l in db.Set<BomLine>()
                        join i in db.StockItems on l.StockItemId equals i.Id
                        where l.ProductId == b.Id
                        select Math.Round(Math.Round(l.QtyPerDoor * (1 + l.WastePct / 100m), 4) * i.Cost, 3) * (l.Color == null ? 1m : 0m)).Sum(),
                ColorCost = (from l in db.Set<BomLine>()
                             join i in db.StockItems on l.StockItemId equals i.Id
                             where l.ProductId == b.Id && l.Color != null
                             select Math.Round(Math.Round(l.QtyPerDoor * (1 + l.WastePct / 100m), 4) * i.Cost, 3)).Sum(),
            })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            r => r.Id,
            r => decimal.Round(r.Cost + (r.Colors <= 0 ? r.ColorCost : r.ColorCost / r.Colors), 3, MidpointRounding.AwayFromZero));
    }

    /// <summary>The lines of every BOM, with the item name, unit and cost, by product id: one query (the lines joined to the stock items), in line order.</summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<BomLineResponse>>> LinesByProductAsync(CancellationToken cancellationToken)
    {
        var rows = await (from l in db.Set<BomLine>().AsNoTracking()
                          join i in db.StockItems.AsNoTracking() on l.StockItemId equals i.Id
                          orderby l.ProductId, l.LineNo
                          select new { l.ProductId, l.LineNo, l.StockItemId, i.Name, i.Unit, i.Cost, l.QtyPerDoor, l.WastePct, l.Color, l.ScalesWithArea })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.ProductId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<BomLineResponse>)[.. g.Select(r => new BomLineResponse(
                r.LineNo,
                r.StockItemId,
                r.Name,
                r.Unit,
                r.QtyPerDoor,
                r.WastePct,
                QtyWithWaste(r.QtyPerDoor, r.WastePct),
                r.Cost,
                LineCost(r.QtyPerDoor, r.WastePct, r.Cost),
                r.Color,
                r.ScalesWithArea))]);
    }

    public static decimal QtyWithWaste(decimal qtyPerDoor, decimal wastePct) =>
        decimal.Round(qtyPerDoor * (1 + wastePct / 100m), 4, MidpointRounding.AwayFromZero);

    public static decimal LineCost(decimal qtyPerDoor, decimal wastePct, decimal unitCost) =>
        decimal.Round(QtyWithWaste(qtyPerDoor, wastePct) * unitCost, 3, MidpointRounding.AwayFromZero);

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
            item is null ? null : LineCost(line.QtyPerDoor, line.WastePct, item.Cost),
            line.Color,
            line.ScalesWithArea);
    }
}
