namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>A watched line before it is costed (R1): an open quote line or an order item in the measure stage, with the price of one door (R2).</summary>
internal sealed record MarginLineInput(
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
    string Status,
    int? Stage,
    DateTimeOffset DocAt);
