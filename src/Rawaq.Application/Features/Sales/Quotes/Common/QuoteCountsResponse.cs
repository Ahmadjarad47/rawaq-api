namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// The tab counters and KPI of the quotes screen: <c>openValue</c> is the total of the new and contacted quotes. Spec 22: <c>followUpDue</c> (open, follow-up today or earlier),
/// <c>expiring</c> (open, ending within the settings days) and <c>expired</c> (open, past its validity).
/// </summary>
public sealed record QuoteCountsResponse(int All, int New, int Contacted, int Converted, int Lost, decimal OpenValue, int FollowUpDue, int Expiring, int Expired);
