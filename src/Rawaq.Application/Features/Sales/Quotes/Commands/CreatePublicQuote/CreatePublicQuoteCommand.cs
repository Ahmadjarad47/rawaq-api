using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.CreatePublicQuote;

/// <summary>
/// R1 to R12: a quote request from the public site (anonymous). The server prices every line again (the browser's numbers are not read; a
/// <c>ClientTotal</c> that differs only logs a warning, R9), numbers the quote <c>Q-NNNN</c> from the counter (R10) and writes the <c>quote</c>
/// activity line, all in one transaction. <c>Source</c> is <c>configurator</c> or <c>contact</c>.
/// </summary>
public sealed record CreatePublicQuoteCommand(
    string CustomerName,
    string Phone,
    string? Email,
    string? City,
    string? Notes,
    string Source,
    DateOnly? Eta,
    IReadOnlyList<QuoteLineInput> Lines,
    decimal? ClientTotal) : ICommand<PublicQuoteResponse>, ITransactionalCommand;
