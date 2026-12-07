using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Api.Endpoints.Sales.Quotes.Common;

/// <summary>
/// The body of a public quote request. <c>source</c> is configurator or contact. A line has ids and sizes only: no price is read.
/// <c>accessoryIds</c> missing means the default accessories, [] means none. <c>clientTotal</c> is only compared (a warning in the log).
/// <c>website</c> is the hidden bot trap and must stay empty.
/// </summary>
public sealed record PublicQuoteRequest(
    string CustomerName,
    string Phone,
    string? Email,
    string? City,
    string? Notes,
    string Source,
    DateOnly? Eta,
    IReadOnlyList<QuoteLineInput>? Lines,
    decimal? ClientTotal,
    string? Website) : IHoneypotRequest;
