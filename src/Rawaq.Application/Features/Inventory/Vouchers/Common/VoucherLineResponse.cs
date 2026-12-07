namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>A voucher line with the item's name, unit and current cost; <c>Value</c> is <c>qty x cost</c>.</summary>
public sealed record VoucherLineResponse(Guid ItemId, string ItemName, string Unit, decimal Cost, decimal Qty, decimal Value);
