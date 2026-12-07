using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>The purchase order rule that needs the database: every item of the lines exists (a stopped item may still be bought).</summary>
internal static class PoChecks
{
    public static async Task<Result> EnsureItemsAsync(this IApplicationDbContext db, IEnumerable<Guid> itemIds, CancellationToken cancellationToken)
    {
        var wanted = itemIds.Distinct().ToList();
        if (wanted.Count == 0)
        {
            return Result.Success();
        }

        var found = await db.StockItems.AsNoTracking().CountAsync(i => wanted.Contains(i.Id), cancellationToken);
        return found == wanted.Count ? Result.Success() : PurchaseOrderErrors.ItemNotFound;
    }
}
