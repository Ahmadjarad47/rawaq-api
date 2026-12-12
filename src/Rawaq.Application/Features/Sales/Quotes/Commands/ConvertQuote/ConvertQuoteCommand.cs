using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.ConvertQuote;

/// <summary>
/// Spec 05 section 4.1: turns a quote into an order in one transaction (If-Match of the quote, needs <c>orders.create</c>): the customer is matched by phone
/// (the oldest active one, an inactive one comes back active) or created as <c>individual</c>, the order is made from the lines (unit price plus the
/// accessories per door), and the quote becomes <c>converted</c> with the order (spec 22 R8: allowed even when the quote is past its validity, the response then says <c>wasExpired</c>; the follow-up is cleared). Refused: already converted (<c>Quote.AlreadyConverted</c>), no lines
/// (<c>Quote.NoLines</c>), a product that is gone (<c>Quote.ProductMissing</c>).
/// </summary>
public sealed record ConvertQuoteCommand(Guid Id, uint ExpectedVersion) : ICommand<ConvertQuoteResponse>, ITransactionalCommand;
