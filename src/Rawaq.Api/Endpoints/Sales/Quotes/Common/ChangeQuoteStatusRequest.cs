using Rawaq.Domain.Sales;

namespace Rawaq.Api.Endpoints.Sales.Quotes.Common;

/// <summary>The body of the status change: new, contacted, converted or lost (converted is refused here). <c>lostReason</c> (an active <c>lost-reason</c> code) is required for <c>lost</c> (spec 22 R5); <c>lostNote</c> is optional, up to 300.</summary>
public sealed record ChangeQuoteStatusRequest(QuoteStatus Status, string? LostReason = null, string? LostNote = null);
