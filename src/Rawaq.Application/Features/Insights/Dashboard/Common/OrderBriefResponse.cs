namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>An active order on the dashboard lists: <c>LateDays</c> is the days past the due date (0 when not late).</summary>
public sealed record OrderBriefResponse(Guid OrderId, string OrderNo, string CustomerName, DateOnly DueDate, int LateDays, decimal Due, int Stage);
