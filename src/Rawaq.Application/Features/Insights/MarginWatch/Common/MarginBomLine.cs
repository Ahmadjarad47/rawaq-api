namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>A BOM line with the item it uses (the item's current cost, name and unit).</summary>
internal sealed record MarginBomLine(
    Guid ProductId,
    Guid StockItemId,
    string ItemName,
    string Unit,
    decimal QtyPerDoor,
    decimal WastePct,
    string? Color,
    bool ScalesWithArea,
    decimal Cost);
