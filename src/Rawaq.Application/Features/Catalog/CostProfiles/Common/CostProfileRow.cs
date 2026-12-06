namespace Rawaq.Application.Features.Catalog.CostProfiles.Common;

/// <summary>
/// A row of the costs screen: one per product, with or without a profile (<c>hasProfile</c>; the costs are then zero and <c>version</c> is null).
/// <c>profit</c> = price - unitCost, <c>marginPct</c> = profit / price x 100, <c>lowMargin</c> = marginPct below 25.
/// <c>bomMaterialCost</c> is the material cost of the product BOM (null when it has none or the inventory part is not there).
/// </summary>
public sealed record CostProfileRow(
    Guid ProductId,
    string Name,
    string NameEn,
    string Type,
    string Family,
    decimal Price,
    bool Active,
    bool HasProfile,
    decimal MaterialCost,
    decimal LaborCost,
    decimal OverheadPct,
    decimal UnitCost,
    decimal Profit,
    decimal MarginPct,
    bool LowMargin,
    decimal? BomMaterialCost,
    uint? Version);
