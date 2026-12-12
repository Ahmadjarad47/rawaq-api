using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.ChangeQuoteStatus;

/// <summary>
/// R13: moves a quote between new, contacted and lost (If-Match). The same status is a no-op; converted is never set by hand. Spec 22 R5: <c>lost</c> needs <c>LostReason</c>
/// (an active <c>lost-reason</c> code) and may carry a note (up to 300 characters); R6 and R7 set the follow-up day.
/// </summary>
public sealed record ChangeQuoteStatusCommand(Guid Id, QuoteStatus Status, string? LostReason, string? LostNote, uint ExpectedVersion) : ICommand<QuoteResponse>;
