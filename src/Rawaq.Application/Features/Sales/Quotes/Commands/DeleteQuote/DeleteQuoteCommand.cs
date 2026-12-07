using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.DeleteQuote;

/// <summary>R16: deletes a new or lost quote that was never converted (spam), with its lines (If-Match).</summary>
public sealed record DeleteQuoteCommand(Guid Id, uint ExpectedVersion) : ICommand;
