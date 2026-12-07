using Rawaq.Domain.Sales;

namespace Rawaq.Api.Endpoints.Sales.Quotes.Common;

/// <summary>The body of the status change: new, contacted, converted or lost (converted is refused here).</summary>
public sealed record ChangeQuoteStatusRequest(QuoteStatus Status);
