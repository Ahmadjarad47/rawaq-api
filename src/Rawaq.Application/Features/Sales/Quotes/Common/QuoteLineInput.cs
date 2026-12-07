namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// One line of a public quote request: identifiers and dimensions only (R7 to R9, the price is the server's). <c>AccessoryIds</c> missing (null)
/// means the default accessories, an empty list means none.
/// </summary>
public sealed record QuoteLineInput(Guid ProductId, string Color, int Width, int Height, int Qty, IReadOnlyList<string>? AccessoryIds);
