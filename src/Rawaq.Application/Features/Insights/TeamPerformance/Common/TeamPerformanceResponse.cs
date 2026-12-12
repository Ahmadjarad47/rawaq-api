namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>The team performance report of a period: <c>WorkDays</c> are the working days it counted (R6), <c>CommissionVisible</c> says whether the commission column is filled.</summary>
public sealed record TeamPerformanceResponse(DateOnly From, DateOnly To, int WorkDays, bool CommissionVisible, IReadOnlyList<TeamPerformanceRow> Teams, TeamPerformanceTotals Totals);
