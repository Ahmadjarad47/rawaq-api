using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Insights.Common;

namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>
/// The profit statements (spec 09 section 5), shared by the dashboard (all time) and the profit report (a period). R6: the unit cost of a product is
/// <c>(material + labor) x (1 + overhead / 100)</c>. Every statement is one <c>GROUP BY</c>; <c>{0}</c> is the first day counted (null = all time).
/// </summary>
internal static class ProfitSql
{
    private const string UnitCosts = """
        WITH uc AS (SELECT product_id, (material_cost + labor_cost) * (1 + overhead_pct / 100) AS unit_cost FROM catalog.cost_profiles)
        """;

    private const string Stats = UnitCosts + """

        , per_order AS (
            SELECT o.id, o.total, bool_and(uc.unit_cost IS NOT NULL) AS costed, sum(i.qty * uc.unit_cost) AS cost
            FROM sales.orders o
            JOIN sales.order_items i ON i.order_id = o.id
            LEFT JOIN uc ON uc.product_id = i.product_id
            WHERE o.status <> 'cancelled' AND ({0}::date IS NULL OR o.order_date >= {0}::date) AND ({1}::date IS NULL OR o.order_date <= {1}::date)
            GROUP BY o.id, o.total)
        SELECT COALESCE(sum(total) FILTER (WHERE costed), 0) AS revenue,
               COALESCE(sum(cost) FILTER (WHERE costed), 0) AS cost,
               count(*) FILTER (WHERE costed) AS orders_costed,
               count(*) FILTER (WHERE NOT costed) AS orders_missing_cost
        FROM per_order
        """;

    private const string ByType = UnitCosts + """

        SELECT p.type AS key, p.type AS name, sum(i.qty) AS qty, sum(i.qty * i.unit_price) AS revenue, sum(i.qty * uc.unit_cost) AS cost
        FROM sales.order_items i
        JOIN sales.orders o ON o.id = i.order_id
        JOIN catalog.products p ON p.id = i.product_id
        JOIN uc ON uc.product_id = i.product_id
        WHERE o.status <> 'cancelled' AND ({0}::date IS NULL OR o.order_date >= {0}::date) AND ({1}::date IS NULL OR o.order_date <= {1}::date)
        GROUP BY p.type
        """;

    private const string ByCustomer = UnitCosts + """

        SELECT o.customer_id::text AS key, c.name AS name, sum(i.qty) AS qty, sum(i.qty * i.unit_price) AS revenue, sum(i.qty * uc.unit_cost) AS cost
        FROM sales.order_items i
        JOIN sales.orders o ON o.id = i.order_id
        JOIN crm.customers c ON c.id = o.customer_id
        JOIN uc ON uc.product_id = i.product_id
        WHERE o.status <> 'cancelled' AND ({0}::date IS NULL OR o.order_date >= {0}::date) AND ({2}::date IS NULL OR o.order_date <= {2}::date)
        GROUP BY o.customer_id, c.name
        ORDER BY sum(i.qty * i.unit_price) DESC, c.name
        LIMIT {1}
        """;

    public static async Task<ProfitStatsResponse> StatsAsync(IRawSql sql, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var row = (await sql.QueryAsync<ProfitStatsRow>(Stats, [from, to], cancellationToken)).Single();
        var profit = row.Revenue - row.Cost;
        return new ProfitStatsResponse(Money.Round(row.Revenue), Money.Round(row.Cost), Money.Round(profit), Money.Percent(profit, row.Revenue), (int)row.OrdersCosted, (int)row.OrdersMissingCost);
    }

    public static async Task<IReadOnlyList<ProfitRowResponse>> ByTypeAsync(IRawSql sql, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var rows = await sql.QueryAsync<ProfitGroupRow>(ByType, [from, to], cancellationToken);
        return
        [
            .. rows.OrderByDescending(r => r.Revenue).ThenBy(r => r.Key, StringComparer.Ordinal)
                .Select(r => new ProfitRowResponse(r.Key, r.Qty, Money.Round(r.Revenue), Money.Round(r.Cost), Money.Round(r.Revenue - r.Cost), Money.Percent(r.Revenue - r.Cost, r.Revenue))),
        ];
    }

    public static async Task<IReadOnlyList<CustomerProfitRowResponse>> ByCustomerAsync(IRawSql sql, DateOnly? from, DateOnly? to, int limit, CancellationToken cancellationToken)
    {
        var rows = await sql.QueryAsync<ProfitGroupRow>(ByCustomer, [from, limit, to], cancellationToken);
        return
        [
            .. rows.Select(r => new CustomerProfitRowResponse(Guid.Parse(r.Key), r.Name, r.Qty, Money.Round(r.Revenue), Money.Round(r.Cost), Money.Round(r.Revenue - r.Cost), Money.Percent(r.Revenue - r.Cost, r.Revenue))),
        ];
    }
}
