namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>
/// One line (a quote line, or an order item still in the measure stage) whose margin is under the limit (spec 23 section 5). <c>Margin</c> is a percentage of the price; <c>MarginBefore</c> the same with the
/// materials at their price before the window's changes; <c>LossKwd</c> what the line is short of the limit in dinars; <c>Reason</c> is <c>materials</c> (a price rose, see <c>Drivers</c>) or <c>price</c>
/// (the selling price itself is low). <c>Stage</c> is set for orders only.
/// </summary>
public sealed record MarginWatchRow(
    string Kind,
    Guid DocId,
    string DocNo,
    Guid LineId,
    int LineNo,
    string CustomerName,
    Guid ProductId,
    string ProductName,
    string? Color,
    int? Width,
    int? Height,
    int Qty,
    decimal Price,
    decimal UnitCost,
    decimal Margin,
    decimal MarginBefore,
    decimal MinMargin,
    decimal LossKwd,
    string Reason,
    IReadOnlyList<MarginDriverResponse> Drivers,
    string Status,
    int? Stage,
    DateTimeOffset DocAt);
