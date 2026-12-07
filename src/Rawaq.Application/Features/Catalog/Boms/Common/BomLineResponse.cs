namespace Rawaq.Application.Features.Catalog.Boms.Common;

/// <summary>One BOM line. <c>qtyWithWaste</c> = qty x (1 + waste / 100); <c>lineCost</c> = qtyWithWaste x unitCost. <c>color</c> (null = every colour) and <c>scalesWithArea</c> feed the delivery-date engine. Name, unit and costs are null when the stock item is not known.</summary>
public sealed record BomLineResponse(
    int LineNo,
    Guid ItemId,
    string? ItemName,
    string? Unit,
    decimal QtyPerDoor,
    decimal WastePct,
    decimal QtyWithWaste,
    decimal? UnitCost,
    decimal? LineCost,
    string? Color = null,
    bool ScalesWithArea = false);
