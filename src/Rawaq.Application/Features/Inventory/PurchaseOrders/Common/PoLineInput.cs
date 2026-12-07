namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>One line of a purchase order request: the stock item, the quantity and the cost of one unit (three decimals at most each).</summary>
public sealed record PoLineInput(Guid ItemId, decimal Qty, decimal UnitCost);
