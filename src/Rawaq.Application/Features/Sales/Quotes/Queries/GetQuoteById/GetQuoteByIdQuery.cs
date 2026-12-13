using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteById;

/// <summary>
/// One quote with its lines, accessories and (spec 22) the messages sent to the customer about it. Not cached: <c>expired</c> depends on the day and the messages change on their own table.
/// </summary>
public sealed record GetQuoteByIdQuery(Guid Id) : IQuery<QuoteResponse>;
