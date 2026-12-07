namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>An accessory of a quote line with its snapshot names.</summary>
public sealed record QuoteAccessoryResponse(string Id, string Name, string NameEn, decimal Price);
