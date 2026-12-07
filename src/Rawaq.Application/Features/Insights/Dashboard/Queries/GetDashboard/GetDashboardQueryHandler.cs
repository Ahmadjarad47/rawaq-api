using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Application.Features.Insights.Dashboard.Common;
using Rawaq.Application.Features.Insights.Profit.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Insights.Dashboard.Queries.GetDashboard;

/// <summary>Spec 09 R1 to R4 and R6 to R8 for the dashboard: about a dozen statements, none of them reads rows to loop over (counts, sums and short <c>LIMIT</c> lists).</summary>
internal sealed class GetDashboardQueryHandler(IRawSql sql, IMasterDataReader masterData) : IQueryHandler<GetDashboardQuery, DashboardResponse>
{
    public async ValueTask<Result<DashboardResponse>> Handle(GetDashboardQuery query, CancellationToken cancellationToken)
    {
        var today = query.Today;

        var statuses = (await DashboardSql.StatusesAsync(sql, today, cancellationToken)).ToDictionary(r => r.Key, r => (int)r.N);
        int Count(string key) => statuses.GetValueOrDefault(key);
        var counts = new StatusCountsResponse(statuses.Values.Sum(), Count("pending"), Count("in-progress"), Count("completed"), Count("cancelled"), Count("overdue"));

        var stages = (await DashboardSql.StagesAsync(sql, cancellationToken)).ToDictionary(r => r.Key, r => (int)r.N);
        var stageCounts = Enumerable.Range(0, OrderStages.Count).Select(s => stages.GetValueOrDefault(s.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToList();

        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var money = await DashboardSql.RevenueAsync(sql, monthStart, cancellationToken);
        var revenue = new RevenueSummaryResponse(
            Money.Round(money.Sales), Money.Round(money.Collected), Money.Round(money.Sales - money.Collected), Money.WholePercent(money.Collected, money.Sales));
        var month = new MonthSummaryResponse(Money.Round(money.MonthSales), Money.Round(money.MonthCollected));

        var sold = (await DashboardSql.SalesByTypeAsync(sql, cancellationToken)).ToDictionary(r => r.Type, r => r.Value);
        var types = (await masterData.GetLookupsAsync(LookupKinds.DoorType, cancellationToken)).Where(l => l.Active).ToList();
        var typeTotal = types.Sum(t => sold.GetValueOrDefault(t.Code));
        var salesByType = types
            .Select(t => new SalesByTypeResponse(t.Code, Money.Round(sold.GetValueOrDefault(t.Code)), Money.WholePercent(sold.GetValueOrDefault(t.Code), typeTotal)))
            .ToList();

        var profit = await ProfitSql.StatsAsync(sql, null, null, cancellationToken);

        var overdue = new OrderBriefListResponse(counts.Overdue, [.. (await DashboardSql.OverdueAsync(sql, today, cancellationToken)).Select(r => Brief(r, today))]);
        var dueSoon = new OrderBriefListResponse(
            await DashboardSql.DueSoonCountAsync(sql, today, cancellationToken),
            [.. (await DashboardSql.DueSoonAsync(sql, today, cancellationToken)).Select(r => Brief(r, today))]);

        var low = (await DashboardSql.LowStockCountsAsync(sql, cancellationToken)).ToDictionary(r => r.Key, r => (int)r.N);
        var lowTop = (await DashboardSql.LowStockTopAsync(sql, cancellationToken))
            .Select(r => new LowStockItemResponse(r.Id, r.Name, r.Qty, r.MinQty, r.Unit, StockRules.Level(r.Qty, r.MinQty)))
            .ToList();
        var lowStock = new LowStockResponse(low.GetValueOrDefault("low"), low.GetValueOrDefault("out"), lowTop);

        var next = await DashboardSql.NextDueAsync(sql, today, cancellationToken);
        return new DashboardResponse(counts, stageCounts, revenue, month, salesByType, profit, overdue, dueSoon, lowStock, next is null ? null : new NextDueResponse(next.OrderId, next.OrderNo));
    }

    private static OrderBriefResponse Brief(OrderBriefRow row, DateOnly today) =>
        new(row.OrderId, row.OrderNo, row.CustomerName, row.DueDate, Math.Max(0, today.DayNumber - row.DueDate.DayNumber), Money.Round(row.Due), row.Stage);
}
