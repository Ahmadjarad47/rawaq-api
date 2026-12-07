using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>What the public site gets back after sending a quote request: the numbers the server calculated.</summary>
public sealed record PublicQuoteResponse(
    Guid Id,
    string No,
    QuoteStatus Status,
    QuoteSource Source,
    decimal Total,
    DateOnly? Eta,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PublicQuoteLineResponse> Lines);

