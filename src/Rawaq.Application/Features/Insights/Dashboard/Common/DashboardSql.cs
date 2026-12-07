using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>
/// The dashboard statements (spec 09 section 5). Each is a small aggregate or a <c>LIMIT</c> list on an existing index (<c>orders (status, due_date)</c>, <c>orders (status, stage)</c>,
/// <c>ix_stock_items_low</c>); <c>{0}</c> is today (Kuwait) unless noted.
/// </summary>
internal static class DashboardSql
{
    public const int TopOrders = 5;
    public const int TopStock = 6;

    private const string Statuses = """
        SELECT CASE WHEN status IN ('pending', 'in-progress') AND due_date < {0}::date THEN 'overdue' ELSE status END AS key, count(*) AS n
        FROM sales.orders
        GROUP BY 1
        """;

    private const string Stages = """
        SELECT stage::text AS key, count(*) AS n FROM sales.orders WHERE status IN ('pending', 'in-progress') GROUP BY stage
        """;

    /// <summary>{0} is the first day of the month and {1} the first day of the next.</summary>
    private const string Revenue = """
        SELECT (SELECT COALESCE(sum(total), 0) FROM sales.orders WHERE status <> 'cancelled') AS sales,
               (SELECT COALESCE(sum(paid), 0) FROM sales.orders WHERE status <> 'cancelled') AS collected,
               (SELECT COALESCE(sum(total), 0) FROM sales.orders WHERE status <> 'cancelled' AND order_date >= {0}::date AND order_date < {1}::date) AS month_sales,
               (SELECT COALESCE(sum(p.amount), 0) FROM sales.order_payments p JOIN sales.orders o ON o.id = p.order_id
                 WHERE o.status <> 'cancelled' AND p.paid_on >= {0}::date AND p.paid_on < {1}::date) AS month_collected
        """;

    private const string SalesByType = """
        SELECT p.type AS type, sum(i.qty * i.unit_price) AS value
        FROM sales.order_items i
        JOIN sales.orders o ON o.id = i.order_id
        JOIN catalog.products p ON p.id = i.product_id
        WHERE o.status <> 'cancelled'
        GROUP BY p.type
        """;

    /// <summary>{0} today, {1} the last day of the window (today + 7), {2} the number of rows.</summary>
    private const string Overdue = """
        SELECT o.id AS order_id, o.order_no AS order_no, c.name AS customer_name, o.due_date AS due_date, o.due AS due, o.stage::int AS stage
        FROM sales.orders o
        JOIN crm.customers c ON c.id = o.customer_id
        WHERE o.status IN ('pending', 'in-progress') AND o.due_date < {0}::date
        ORDER BY o.due_date, o.order_no
        LIMIT {1}
        """;

    private const string DueSoon = """
        SELECT o.id AS order_id, o.order_no AS order_no, c.name AS customer_name, o.due_date AS due_date, o.due AS due, o.stage::int AS stage
        FROM sales.orders o
        JOIN crm.customers c ON c.id = o.customer_id
        WHERE o.status IN ('pending', 'in-progress') AND o.due_date >= {0}::date AND o.due_date <= {1}::date
        ORDER BY o.due_date, o.order_no
        LIMIT {2}
        """;

    private const string DueSoonCount = """
        SELECT 'dueSoon' AS key, count(*) AS n FROM sales.orders WHERE status IN ('pending', 'in-progress') AND due_date >= {0}::date AND due_date <= {1}::date
        """;

    private const string LowStockCount = """
        SELECT 'low' AS key, count(*) AS n FROM inventory.stock_items WHERE active AND qty <= min_qty
        UNION ALL
        SELECT 'out' AS key, count(*) AS n FROM inventory.stock_items WHERE active AND qty <= min_qty AND qty <= 0
        """;

    private const string LowStockTop = """
        SELECT id AS id, name AS name, qty AS qty, min_qty AS min_qty, unit AS unit
        FROM inventory.stock_items
        WHERE active AND qty <= min_qty
        ORDER BY (qty > 0), name, id
        LIMIT {0}
        """;

    private const string NextDue = """
        SELECT o.id AS order_id, o.order_no AS order_no
        FROM sales.orders o
        WHERE o.status IN ('pending', 'in-progress') AND o.stage < 4
        ORDER BY (o.due_date < {0}::date),
                 CASE WHEN o.due_date >= {0}::date THEN o.due_date END,
                 CASE WHEN o.due_date < {0}::date THEN o.due_date END DESC,
                 o.order_no
        LIMIT 1
        """;

    public static Task<List<CountRow>> StatusesAsync(IRawSql sql, DateOnly today, CancellationToken cancellationToken) =>
        sql.QueryAsync<CountRow>(Statuses, [today], cancellationToken);

    public static Task<List<CountRow>> StagesAsync(IRawSql sql, CancellationToken cancellationToken) =>
        sql.QueryAsync<CountRow>(Stages, [], cancellationToken);

    public static async Task<RevenueRow> RevenueAsync(IRawSql sql, DateOnly monthStart, CancellationToken cancellationToken) =>
        (await sql.QueryAsync<RevenueRow>(Revenue, [monthStart, monthStart.AddMonths(1)], cancellationToken)).Single();

    public static Task<List<TypeSalesRow>> SalesByTypeAsync(IRawSql sql, CancellationToken cancellationToken) =>
        sql.QueryAsync<TypeSalesRow>(SalesByType, [], cancellationToken);

    public static Task<List<OrderBriefRow>> OverdueAsync(IRawSql sql, DateOnly today, CancellationToken cancellationToken) =>
        sql.QueryAsync<OrderBriefRow>(Overdue, [today, TopOrders], cancellationToken);

    public static Task<List<OrderBriefRow>> DueSoonAsync(IRawSql sql, DateOnly today, CancellationToken cancellationToken) =>
        sql.QueryAsync<OrderBriefRow>(DueSoon, [today, today.AddDays(7), TopOrders], cancellationToken);

    public static async Task<int> DueSoonCountAsync(IRawSql sql, DateOnly today, CancellationToken cancellationToken) =>
        (int)(await sql.QueryAsync<CountRow>(DueSoonCount, [today, today.AddDays(7)], cancellationToken)).Single().N;

    public static Task<List<CountRow>> LowStockCountsAsync(IRawSql sql, CancellationToken cancellationToken) =>
        sql.QueryAsync<CountRow>(LowStockCount, [], cancellationToken);

    public static Task<List<LowStockRow>> LowStockTopAsync(IRawSql sql, CancellationToken cancellationToken) =>
        sql.QueryAsync<LowStockRow>(LowStockTop, [TopStock], cancellationToken);

    public static async Task<NextDueRow?> NextDueAsync(IRawSql sql, DateOnly today, CancellationToken cancellationToken) =>
        (await sql.QueryAsync<NextDueRow>(NextDue, [today], cancellationToken)).SingleOrDefault();
}
