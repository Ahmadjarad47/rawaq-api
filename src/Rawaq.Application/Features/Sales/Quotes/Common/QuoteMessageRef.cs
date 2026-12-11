using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>A message to the customer about the quote (spec 22 section 5), from the outbound messages of part 18 by their subject.</summary>
public sealed record QuoteMessageRef(Guid Id, MessageStatus Status, MessageChannel Channel, DateTimeOffset QueuedAt, DateTimeOffset? SentAt);
