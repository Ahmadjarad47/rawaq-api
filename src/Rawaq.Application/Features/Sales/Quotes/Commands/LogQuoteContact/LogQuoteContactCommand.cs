using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.LogQuoteContact;

/// <summary>
/// Spec 22 R2 and R3: records a contact with the customer of an open quote (<c>quotes.edit</c>, If-Match): the last contact is now, the next follow-up is <c>NextFollowUp</c>
/// (today to today + 90) or the default days from today, a new quote becomes contacted, and an activity line is written. A closed quote is <c>Quote.Closed</c>.
/// </summary>
public sealed record LogQuoteContactCommand(Guid Id, string? Note, DateOnly? NextFollowUp, uint ExpectedVersion) : ICommand<QuoteResponse>, ITransactionalCommand;
