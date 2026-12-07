using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>Source <c>voucher-lines</c> (R7): the voucher lines of the item (index <c>ix_voucher_lines_item</c>).</summary>
internal sealed class VoucherLinesUsageCounter(IApplicationDbContext db) : IUsageCounter<StockItem>
{
    public string Source => "voucher-lines";

    public Task<int> CountAsync(StockItem target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Set<VoucherLine>().CountAsync(l => l.ItemId == id, cancellationToken);
    }
}
