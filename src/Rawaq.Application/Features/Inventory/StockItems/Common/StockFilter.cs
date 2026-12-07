namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>
/// The filters of the stock list and the export (spec 07 section 5). <c>Q</c> searches the item name and the supplier; <c>Category</c> is a <c>stock-category</c> code;
/// <c>Level</c> is <c>ok</c>, <c>low</c> (above zero, at or below the minimum) or <c>out</c> (zero); <c>Active</c> keeps the active or the inactive items; <c>Supplier</c> matches the supplier
/// name exactly (ignoring case). <c>Sort</c> is <c>name</c> (the default), <c>qty</c> or <c>value</c>, with <c>-</c> in front for descending.
/// </summary>
public sealed record StockFilter(string? Q, string? Category, string? Level, bool? Active, string? Supplier, string? Sort)
{
    public static readonly IReadOnlyList<string> Levels = ["ok", "low", "out"];

    public static readonly IReadOnlyList<string> SortFields = ["name", "-name", "qty", "-qty", "value", "-value"];
}
