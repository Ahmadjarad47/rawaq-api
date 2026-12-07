namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>What a conversion made: the quote and its new version (also the ETag), the order, and the customer (<c>CustomerCreated</c> when it was made by the conversion).</summary>
public sealed record ConvertQuoteResponse(Guid QuoteId, string QuoteNo, Guid OrderId, string OrderNo, Guid CustomerId, bool CustomerCreated, uint QuoteVersion);
