namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>A priced line of the public response (<c>type</c> is the door type code).</summary>
public sealed record PublicQuoteLineResponse(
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
    IReadOnlyList<PublicQuoteAccessoryResponse> Accessories,
    decimal LineTotal);
