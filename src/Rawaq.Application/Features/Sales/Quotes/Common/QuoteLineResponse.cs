namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>A line of the detail: the snapshot with the accessory names.</summary>
public sealed record QuoteLineResponse(
    int LineNo,
    Guid ProductId,
    string ProductName,
    string ProductNameEn,
    string Type,
    string Family,
    string Color,
    int Width,
    int Height,
    int Qty,
    decimal UnitPrice,
    decimal AccessoriesPerDoor,
    decimal LineTotal,
    IReadOnlyList<QuoteAccessoryResponse> Accessories);
