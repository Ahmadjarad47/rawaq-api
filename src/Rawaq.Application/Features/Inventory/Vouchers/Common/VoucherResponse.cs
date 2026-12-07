using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>
/// One voucher with its lines (the sheet to print) and the answer of every write. <c>OrderNo</c> is the linked order's number; <c>Qty</c> and <c>Value</c> are the totals of the lines
/// (<c>Value</c> at the current costs). <c>Version</c> is the ETag.
/// </summary>
public sealed record VoucherResponse(
    Guid Id,
    string No,
    Guid? OrderId,
    string? OrderNo,
    DateOnly Date,
    VoucherStatus Status,
    string? Note,
    string? IssuedBy,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? CancelledAt,
    IReadOnlyList<VoucherLineResponse> Lines,
    decimal Qty,
    decimal Value,
    DateTimeOffset CreatedAt,
    uint Version);
