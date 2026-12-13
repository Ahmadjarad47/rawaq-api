namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// What a conversion made: the quote and its new version (also the ETag), the order, and the customer (<c>CustomerCreated</c> when it was made by the conversion).
/// Spec 22 R8: <c>WasExpired</c> warns that the quote was open but past its validity (the conversion went through).
/// </summary>
public sealed record ConvertQuoteResponse(Guid QuoteId, string QuoteNo, Guid OrderId, string OrderNo, Guid CustomerId, bool CustomerCreated, bool WasExpired, uint QuoteVersion);
