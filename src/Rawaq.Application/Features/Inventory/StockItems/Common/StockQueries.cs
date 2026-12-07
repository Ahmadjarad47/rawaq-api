// The Like and ToLower calls are translated to SQL (LIKE on the trigram indexed columns), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311, CA1862
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Search;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The stock list query shared by the list and the export: the filters and the sorting (spec 07 section 5). The level filters match <see cref="StockRules.Level"/>.</summary>
internal static class StockQueries
{
    public static IQueryable<StockItem> Items(IApplicationDbContext db, StockFilter filter)
    {
        var items = db.StockItems.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = filter.Category.Trim();
            items = items.Where(i => EF.Property<string>(i, "CategoryKind") == "stock-category" && i.Category == category);
        }

        items = filter.Level switch
        {
            "out" => items.Where(i => i.Qty <= 0),
            "low" => items.Where(i => i.Qty > 0 && i.Qty <= i.MinQty),
            "ok" => items.Where(i => i.Qty > 0 && i.Qty > i.MinQty),
            _ => items,
        };

        if (filter.Active is { } active)
        {
            items = items.Where(i => i.Active == active);
        }

        if (!string.IsNullOrWhiteSpace(filter.Supplier))
        {
            var supplier = filter.Supplier.Trim().ToLower();
            items = items.Where(i => i.Supplier != null && i.Supplier.ToLower() == supplier);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            // The name against the trigram index on the normalised name (spec 04 R9); the supplier is a small plain column.
            var byName = SearchPattern.Contains(ArabicSearch.Normalize(filter.Q));
            var bySupplier = SearchPattern.Contains(filter.Q!.Trim().ToLower());
            items = items.Where(i =>
                EF.Functions.Like(EF.Property<string>(i, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                || (i.Supplier != null && EF.Functions.Like(i.Supplier.ToLower(), bySupplier, SearchPattern.EscapeCharacter)));
        }

        return filter.Sort switch
        {
            "-name" => items.OrderByDescending(i => i.Name).ThenBy(i => i.Id),
            "qty" => items.OrderBy(i => i.Qty).ThenBy(i => i.Name).ThenBy(i => i.Id),
            "-qty" => items.OrderByDescending(i => i.Qty).ThenBy(i => i.Name).ThenBy(i => i.Id),
            "value" => items.OrderBy(i => i.Qty * i.Cost).ThenBy(i => i.Name).ThenBy(i => i.Id),
            "-value" => items.OrderByDescending(i => i.Qty * i.Cost).ThenBy(i => i.Name).ThenBy(i => i.Id),
            _ => items.OrderBy(i => i.Name).ThenBy(i => i.Id),
        };
    }
}
