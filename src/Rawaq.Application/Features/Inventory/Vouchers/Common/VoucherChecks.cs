using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>The voucher rules that need the database: R10 (the order is active) and R5 (the items exist and a new line's item is active).</summary>
internal static class VoucherChecks
{
    /// <summary>
    /// R10: the linked order exists and is pending or in progress. Checked when the voucher is created or its order changes, so a voucher keeps its order after the order
    /// moves on.
    /// </summary>
    public static async Task<Result> EnsureOrderAsync(this IApplicationDbContext db, Guid? orderId, Guid? currentOrderId, CancellationToken cancellationToken)
    {
        if (orderId is not { } id || id == currentOrderId)
        {
            return Result.Success();
        }

        var status = await db.Orders.AsNoTracking().Where(o => o.Id == id).Select(o => (OrderStatus?)o.Status).FirstOrDefaultAsync(cancellationToken);
        return status is null ? VoucherErrors.OrderNotFound : OrderRules.IsActive(status.Value) ? Result.Success() : VoucherErrors.OrderNotActive;
    }

    /// <summary>R5: every item exists; an item the voucher did not have before must be active (a stopped item stays on the lines it already has).</summary>
    public static async Task<Result> EnsureItemsAsync(
        this IApplicationDbContext db, IEnumerable<Guid> itemIds, IReadOnlySet<Guid> alreadyOnVoucher, CancellationToken cancellationToken)
    {
        var wanted = itemIds.Distinct().ToList();
        var found = await db.StockItems.AsNoTracking().Where(i => wanted.Contains(i.Id)).Select(i => new { i.Id, i.Active }).ToListAsync(cancellationToken);
        if (found.Count != wanted.Count)
        {
            return VoucherErrors.ItemNotFound;
        }

        return found.Any(i => !i.Active && !alreadyOnVoucher.Contains(i.Id)) ? StockItemErrors.Inactive : Result.Success();
    }
}
