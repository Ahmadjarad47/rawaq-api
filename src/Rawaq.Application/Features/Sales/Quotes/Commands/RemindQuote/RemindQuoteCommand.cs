using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.RemindQuote;

/// <summary>
/// Spec 22 R9 and R10: queues the <c>quote-reminder</c> message to the customer of an open quote (<c>quotes.edit</c>, If-Match) through <c>ICustomerMessenger</c>: the counter and the
/// last contact move, an activity line is written. <c>Quote.Closed</c> for a converted or lost quote, <c>Quote.ReminderLimit</c> past the settings limit. <c>Lang</c> null takes the settings language.
/// </summary>
public sealed record RemindQuoteCommand(Guid Id, string? Lang, uint ExpectedVersion) : ICommand<RemindQuoteResponse>, ITransactionalCommand;
