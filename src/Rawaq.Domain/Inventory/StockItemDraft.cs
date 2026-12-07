namespace Rawaq.Domain.Inventory;

/// <summary>The editable fields of a stock item (the quantity is not one of them, R1).</summary>
public sealed record StockItemDraft(
    string Name,
    string Category,
    string Unit,
    decimal MinQty,
    decimal Cost,
    string? Supplier,
    string? MaterialKey,
    bool Active,
    int? LeadDays = null);
