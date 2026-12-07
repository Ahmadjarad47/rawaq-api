using Rawaq.Application.Features.Insights.Profit.Common;

namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>
/// The order and money half of the dashboard (everything but low stock). Cached apart from the stock half so a stock move, the most
/// frequent write, does not throw away the aggregates over every order.
/// </summary>
internal sealed record DashboardOrdersPart(
    StatusCountsResponse StatusCounts,
    IReadOnlyList<int> StageCounts,
    RevenueSummaryResponse Revenue,
    MonthSummaryResponse RevenueMonth,
    IReadOnlyList<SalesByTypeResponse> SalesByType,
    ProfitStatsResponse Profit,
    OrderBriefListResponse Overdue,
    OrderBriefListResponse DueSoon,
    NextDueResponse? NextDue);
