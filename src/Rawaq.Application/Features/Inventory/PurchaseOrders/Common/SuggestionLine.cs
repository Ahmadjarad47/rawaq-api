namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>One suggested purchase line: the quantity to order (a whole number, after the quantity already on order), the item's current cost and why (<c>low</c> or <c>bom</c>).</summary>
public sealed record SuggestionLine(Guid ItemId, string ItemName, string Unit, decimal Qty, decimal UnitCost, string Reason);
