using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>Source <c>stock-moves</c> for a stock item delete (R7): the ledger rows of the item (index <c>ix_stock_moves_item_at</c>).</summary>
internal sealed class StockMovesUsageCounter(IApplicationDbContext db) : IUsageCounter<StockItem>
{
    public string Source => "stock-moves";

    public Task<int> CountAsync(StockItem target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.StockMoves.CountAsync(m => m.ItemId == id, cancellationToken);
    }
}
