namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>One line of a voucher request: the stock item and the quantity to release (three decimals at most).</summary>
public sealed record VoucherLineInput(Guid ItemId, decimal Qty);
