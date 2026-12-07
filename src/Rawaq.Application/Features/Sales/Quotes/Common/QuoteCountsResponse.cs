namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>The tab counters and KPI of the quotes screen: <c>openValue</c> is the total of the new and contacted quotes.</summary>
public sealed record QuoteCountsResponse(int All, int New, int Contacted, int Converted, int Lost, decimal OpenValue);
