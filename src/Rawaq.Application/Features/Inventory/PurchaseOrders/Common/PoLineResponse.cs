namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>A purchase order line with the item's name and unit; <c>LineTotal</c> is <c>qty x unitCost</c> to three decimals.</summary>
public sealed record PoLineResponse(Guid ItemId, string ItemName, string Unit, decimal Qty, decimal UnitCost, decimal LineTotal);
