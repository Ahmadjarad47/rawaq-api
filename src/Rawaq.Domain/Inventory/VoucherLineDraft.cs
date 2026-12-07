namespace Rawaq.Domain.Inventory;

/// <summary>One line a client sends for a voucher: the stock item and the quantity to release.</summary>
public sealed record VoucherLineDraft(Guid ItemId, decimal Qty);
