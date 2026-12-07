namespace Rawaq.Domain.Inventory;

/// <summary>One line a client sends for a purchase order: the item, the quantity and the cost of one unit.</summary>
public sealed record PoLineDraft(Guid ItemId, decimal Qty, decimal UnitCost);
