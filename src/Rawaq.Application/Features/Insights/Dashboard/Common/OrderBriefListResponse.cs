namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>How many orders there are and the first few (by due date, then number).</summary>
public sealed record OrderBriefListResponse(int Count, IReadOnlyList<OrderBriefResponse> Top);
