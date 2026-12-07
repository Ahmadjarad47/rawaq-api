using Rawaq.Application.Features.Insights.Profit.Common;

namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>The dashboard summary (spec 09 section 5): everything the page used to compute with loops over every order.</summary>
public sealed record DashboardResponse(
    StatusCountsResponse StatusCounts,
    IReadOnlyList<int> StageCounts,
    RevenueSummaryResponse Revenue,
    MonthSummaryResponse RevenueMonth,
    IReadOnlyList<SalesByTypeResponse> SalesByType,
    ProfitStatsResponse Profit,
    OrderBriefListResponse Overdue,
    OrderBriefListResponse DueSoon,
    LowStockResponse LowStock,
    NextDueResponse? NextDue);
