namespace Rawaq.Application.Features.Insights.CostChanges.Common;

/// <summary>One price change of any material (the global price history): the item and the same fields as the history of one item.</summary>
public sealed record CostChangeRow(
    Guid StockItemId,
    string ItemName,
    string Unit,
    decimal OldCost,
    decimal NewCost,
    decimal ChangePct,
    string Source,
    string? SourceRef,
    DateTimeOffset ChangedAt,
    string? ChangedByName);
