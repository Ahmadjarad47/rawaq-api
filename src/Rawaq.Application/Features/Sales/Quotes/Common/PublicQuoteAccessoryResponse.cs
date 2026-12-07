namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>An accessory of a public line: its code and the price the server used.</summary>
public sealed record PublicQuoteAccessoryResponse(string Id, decimal Price);
