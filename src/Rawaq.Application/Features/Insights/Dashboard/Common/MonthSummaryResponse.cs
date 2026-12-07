namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>The current Kuwait month: sales by order date and collections by payment date (the last point of the monthly chart).</summary>
public sealed record MonthSummaryResponse(decimal Sales, decimal Collected);
