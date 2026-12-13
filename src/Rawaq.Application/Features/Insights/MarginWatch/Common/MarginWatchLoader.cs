using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>
/// Loads the data of the margin watch with a fixed number of queries whatever the number of lines (S23.19): the watched quote lines and order items (R1), the products with their cost profiles and
/// colour counts, the BOM lines joined to the items, and the cost changes of the look-back window. <c>onlyUsing</c> keeps only the lines whose product uses that stock item (the check after a cost change).
/// </summary>
internal sealed class MarginWatchLoader(IApplicationDbContext db, IClock clock)
{
    public async Task<MarginWatchData> LoadAsync(Guid? onlyUsing, CancellationToken cancellationToken)
    {
        var raw = await db.AppSettings.AsNoTracking()
            .Select(s => new { s.MinMarginPercent, s.MarginLookbackDays, s.CostFromReceipt })
            .FirstOrDefaultAsync(cancellationToken);
        var settings = raw is null ? MarginSettings.Defaults : new MarginSettings(raw.MinMarginPercent, raw.MarginLookbackDays, raw.CostFromReceipt);

        List<Guid>? productScope = null;
        if (onlyUsing is { } stockItemId)
        {
            productScope = await db.Set<BomLine>().AsNoTracking().Where(l => l.StockItemId == stockItemId).Select(l => l.ProductId).Distinct().ToListAsync(cancellationToken);
        }

        var quoteLines = db.Set<QuoteLine>().AsNoTracking()
            .Join(db.Quotes.AsNoTracking(), l => l.QuoteId, q => q.Id, (l, q) => new { Line = l, Quote = q })
            .Where(x => x.Quote.Status == QuoteStatus.New || x.Quote.Status == QuoteStatus.Contacted);
        var orderItems = db.Set<OrderItem>().AsNoTracking()
            .Join(db.Orders.AsNoTracking(), i => i.OrderId, o => o.Id, (i, o) => new { Item = i, Order = o })
            .Where(x => (x.Order.Status == OrderStatus.Pending || x.Order.Status == OrderStatus.InProgress) && x.Order.Stage == 0);
        if (productScope is not null)
        {
            quoteLines = quoteLines.Where(x => productScope.Contains(x.Line.ProductId));
            orderItems = orderItems.Where(x => productScope.Contains(x.Item.ProductId));
        }

        var quotes = await quoteLines
            .Select(x => new
            {
                x.Line.Id, x.Line.LineNo, DocId = x.Quote.Id, x.Quote.No, x.Quote.CustomerName, x.Line.ProductId, x.Line.ProductName, x.Line.Color,
                x.Line.Width, x.Line.Height, x.Line.Qty, x.Line.UnitPrice, x.Quote.Status, x.Quote.CreatedAt,
            })
            .ToListAsync(cancellationToken);
        var orders = await orderItems
            .Join(db.Customers.AsNoTracking(), x => x.Order.CustomerId, c => c.Id, (x, c) => new
            {
                x.Item.Id, x.Item.LineNo, DocId = x.Order.Id, x.Order.No, CustomerName = c.Name, x.Item.ProductId, x.Item.Color,
                x.Item.Width, x.Item.Height, x.Item.Qty, x.Item.UnitPrice, x.Order.Status, x.Order.Stage, x.Order.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var productIds = quotes.Select(q => q.ProductId).Concat(orders.Select(o => o.ProductId)).Distinct().ToList();
        var productRows = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.Width, p.Height }).ToListAsync(cancellationToken);
        var colorCounts = await db.Set<ProductColor>().AsNoTracking().Where(c => productIds.Contains(c.ProductId)).GroupBy(c => c.ProductId)
            .Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Id, g => g.Count, cancellationToken);
        var profiles = await db.CostProfiles.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.MaterialCost, p.LaborCost, p.OverheadPct })
            .ToDictionaryAsync(p => p.Id, cancellationToken);
        var products = productRows.ToDictionary(
            p => p.Id,
            p =>
            {
                var profile = profiles.GetValueOrDefault(p.Id);
                return new MarginProductInfo(
                    p.Id, p.Name, p.Width, p.Height, colorCounts.GetValueOrDefault(p.Id), profile?.MaterialCost, profile?.LaborCost ?? 0m, profile?.OverheadPct ?? 0m);
            });

        var bomRows = await (from l in db.Set<BomLine>().AsNoTracking()
                             join i in db.StockItems.AsNoTracking() on l.StockItemId equals i.Id
                             where productIds.Contains(l.ProductId)
                             orderby l.ProductId, l.LineNo
                             select new MarginBomLine(l.ProductId, l.StockItemId, i.Name, i.Unit, l.QtyPerDoor, l.WastePct, l.Color, l.ScalesWithArea, i.Cost))
            .ToListAsync(cancellationToken);
        var boms = bomRows.GroupBy(l => l.ProductId).ToDictionary(g => g.Key, g => (IReadOnlyList<MarginBomLine>)[.. g]);

        var since = clock.UtcNow.AddDays(-settings.LookbackDays);
        var itemIds = bomRows.Select(l => l.StockItemId).Distinct().ToList();
        var changes = await db.CostChanges.AsNoTracking().Where(c => c.ChangedAt >= since && itemIds.Contains(c.StockItemId)).ToListAsync(cancellationToken);

        var inputs = new List<MarginLineInput>(quotes.Count + orders.Count);
        foreach (var q in quotes)
        {
            inputs.Add(new MarginLineInput(
                MarginWatchKinds.Quote, q.DocId, q.No, q.Id, q.LineNo, q.CustomerName, q.ProductId, q.ProductName, string.IsNullOrWhiteSpace(q.Color) ? null : q.Color,
                q.Width, q.Height, q.Qty, q.UnitPrice, KebabOf(q.Status), null, q.CreatedAt));
        }

        foreach (var o in orders)
        {
            var product = products.GetValueOrDefault(o.ProductId);
            inputs.Add(new MarginLineInput(
                MarginWatchKinds.Order, o.DocId, o.No, o.Id, o.LineNo, o.CustomerName, o.ProductId, product?.Name ?? string.Empty, o.Color,
                o.Width ?? product?.Width, o.Height ?? product?.Height, o.Qty, o.UnitPrice, KebabOf(o.Status), o.Stage, o.CreatedAt));
        }

        return new MarginWatchData(settings, inputs, products, boms, changes);
    }

    private static string KebabOf<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        System.Text.Json.JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());
}
