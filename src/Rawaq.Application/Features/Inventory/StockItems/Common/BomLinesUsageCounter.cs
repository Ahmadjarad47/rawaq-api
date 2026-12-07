using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>Source <c>bom-lines</c> (R7): the BOM lines that use the item as a material (the index of part 03 on <c>bom_lines(stock_item_id)</c>).</summary>
internal sealed class BomLinesUsageCounter(IApplicationDbContext db) : IUsageCounter<StockItem>
{
    public string Source => "bom-lines";

    public Task<int> CountAsync(StockItem target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Set<BomLine>().CountAsync(l => l.StockItemId == id, cancellationToken);
    }
}
