namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>R11: the total row of every kind and of all the teams.</summary>
public sealed record TeamPerformanceTotals(TeamPerformanceTotal All, TeamPerformanceTotal Delivery, TeamPerformanceTotal Installation);
