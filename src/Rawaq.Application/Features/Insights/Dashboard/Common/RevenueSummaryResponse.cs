namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>R4: sales are the totals of the orders that are not cancelled, collected their paid amounts, <c>CollectedPct</c> the whole percentage.</summary>
public sealed record RevenueSummaryResponse(decimal Sales, decimal Collected, decimal Outstanding, int CollectedPct);
