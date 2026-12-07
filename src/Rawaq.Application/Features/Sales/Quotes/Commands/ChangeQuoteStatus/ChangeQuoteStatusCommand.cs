using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.ChangeQuoteStatus;

/// <summary>R13: moves a quote between new, contacted and lost (If-Match). The same status is a no-op; converted is never set by hand.</summary>
public sealed record ChangeQuoteStatusCommand(Guid Id, QuoteStatus Status, uint ExpectedVersion) : ICommand<QuoteResponse>;
