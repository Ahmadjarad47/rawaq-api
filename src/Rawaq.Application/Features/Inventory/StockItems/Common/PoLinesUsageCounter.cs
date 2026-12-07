using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>Source <c>po-lines</c> (R7): the purchase order lines of the item (index <c>ix_po_lines_item</c>).</summary>
internal sealed class PoLinesUsageCounter(IApplicationDbContext db) : IUsageCounter<StockItem>
{
    public string Source => "po-lines";

    public Task<int> CountAsync(StockItem target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Set<PoLine>().CountAsync(l => l.ItemId == id, cancellationToken);
    }
}
