using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Insights.Dashboard.Queries.GetDashboard;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Assistant.Tools.GetDashboardSnapshot;

/// <summary>T1: the dashboard summary of today (part 09); the profit only for <c>accounting.view</c>.</summary>
internal sealed class GetDashboardSnapshotTool : AssistantTool
{
    public override string Name => "get_dashboard_snapshot";

    public override string Description =>
        "Today's overview of the factory: order counts by status (overdue counted apart) and by production stage 0..5 (0 new, 1 cutting, 2 assembly, 3 finishing, 4 ready, 5 delivered), " +
        "all-time sales/collected/outstanding (KWD), this month's sales and collections, the 5 most overdue orders and the 5 due within 7 days, the count of low/out of stock items, " +
        "and the all-time profit when the user may see accounting. Use it for 'how are we doing today' questions or as a starting point.";

    public override string Label => "عم إقرأ ملخص اليوم…";

    public override IReadOnlyList<string> Permissions => [Domain.Identity.Permissions.DashboardView];

    public override JsonElement InputSchema => ToolSchema.Empty;

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var result = await AskAsync(context, new GetDashboardQuery(context.Today), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        var d = result.Value;
        return ToolOutcome.Data(new
        {
            today = context.Today,
            statusCounts = d.StatusCounts,
            stageCounts = d.StageCounts,
            revenueAllTime = d.Revenue,
            revenueThisMonth = d.RevenueMonth,
            overdue = new { d.Overdue.Count, top = d.Overdue.Top.Select(o => new { o.OrderNo, o.CustomerName, o.DueDate, o.LateDays, o.Due, o.Stage }) },
            dueWithin7Days = new { d.DueSoon.Count, top = d.DueSoon.Top.Select(o => new { o.OrderNo, o.CustomerName, o.DueDate, o.Due, o.Stage }) },
            lowStock = new { d.LowStock.Count, d.LowStock.Out },
            profitAllTime = context.Access.Has(Domain.Identity.Permissions.AccountingView) ? d.Profit : null,
        });
    }
}
