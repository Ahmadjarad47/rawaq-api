using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>
/// A stock item as the API shows it (the list rows and the detail). <c>Level</c> is <c>ok</c>, <c>low</c> (at or below <c>MinQty</c>) or <c>out</c> (zero), <c>Value</c> is
/// <c>qty x cost</c> to three decimals; <c>Version</c> is the ETag; <c>CostChanged</c> (part 23) is true only in the answer of an edit that changed the cost.
/// </summary>
public sealed record StockItemResponse(
    Guid Id,
    string Name,
    string Category,
    string Unit,
    decimal Qty,
    decimal MinQty,
    decimal Cost,
    bool Active,
    string? Supplier,
    string? MaterialKey,
    int? LeadDays,
    string Level,
    decimal Value,
    uint Version,
    bool CostChanged = false)
{
    public static StockItemResponse From(StockItem i) => new(
        i.Id,
        i.Name,
        i.Category,
        i.Unit,
        i.Qty,
        i.MinQty,
        i.Cost,
        i.Active,
        i.Supplier,
        i.MaterialKey,
        i.LeadDays,
        StockRules.Level(i.Qty, i.MinQty),
        ValueOf(i.Qty, i.Cost),
        i.Version);

    /// <summary><c>qty x cost</c>, three decimals, half away from zero (the same as the SQL <c>round</c>).</summary>
    public static decimal ValueOf(decimal qty, decimal cost) => decimal.Round(qty * cost, 3, MidpointRounding.AwayFromZero);
}
