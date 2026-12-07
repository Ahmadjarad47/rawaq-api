namespace Rawaq.Api.Endpoints.Inventory.StockItems.Common;

/// <summary>
/// The body of a create and an edit of a stock item. <c>minQty</c> and <c>cost</c> have up to three decimals, <c>category</c> is a <c>stock-category</c> code, <c>materialKey</c> one of the ETA keys
/// (<c>profile_white</c>...), <c>openingQty</c> (create only) the opening balance. <c>qty</c> is accepted only to be refused: the quantity changes by a stock move (400 <c>StockItem.QtyNotEditable</c>).
/// <c>leadDays</c> (0..365 working days, null = the planning default) is the supply lead of the material for the delivery-date engine.
/// </summary>
public sealed record StockItemRequest(
    string? Name,
    string? Category,
    string? Unit,
    decimal? MinQty,
    decimal? Cost,
    string? Supplier,
    string? MaterialKey,
    bool? Active,
    decimal? OpeningQty,
    decimal? Qty,
    int? LeadDays = null);
