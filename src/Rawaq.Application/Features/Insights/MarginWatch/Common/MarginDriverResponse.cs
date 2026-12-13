namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>R7: a material whose price rose inside the look-back window and so pulled the margin of a line down: its price before and after, when and by what it changed, and what it adds to the cost of one door.</summary>
public sealed record MarginDriverResponse(
    Guid StockItemId,
    string Name,
    string Unit,
    decimal OldCost,
    decimal NewCost,
    DateTimeOffset ChangedAt,
    string Source,
    string? SourceRef,
    decimal ImpactPerDoor);
