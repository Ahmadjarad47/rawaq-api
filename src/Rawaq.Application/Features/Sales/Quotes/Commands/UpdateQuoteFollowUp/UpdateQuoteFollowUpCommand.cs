using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.UpdateQuoteFollowUp;

/// <summary>
/// Spec 22 R4: changes the follow-up day and/or the validity of an open quote (<c>quotes.edit</c>, If-Match). A field that is not <c>Set</c> is left alone; a set <c>FollowUpAt</c> of
/// null means no follow-up. A closed quote is <c>Quote.Closed</c>.
/// </summary>
public sealed record UpdateQuoteFollowUpCommand(Guid Id, bool FollowUpSet, DateOnly? FollowUpAt, bool ValidUntilSet, DateOnly? ValidUntil, uint ExpectedVersion)
    : ICommand<QuoteResponse>;
