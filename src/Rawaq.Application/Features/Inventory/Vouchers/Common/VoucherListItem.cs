using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>A voucher row of the list: the number, the order, the status and the totals of its lines (<c>Value</c> = <c>qty x cost</c> at the current costs).</summary>
public sealed record VoucherListItem(
    Guid Id,
    string No,
    Guid? OrderId,
    string? OrderNo,
    DateOnly Date,
    VoucherStatus Status,
    string? IssuedBy,
    int LineCount,
    decimal Qty,
    decimal Value,
    uint Version);
