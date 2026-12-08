namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>
/// The sales statements: one <c>GROUP BY</c> each. <c>{0}</c> and <c>{1}</c> are the first and last day (inclusive); the time statements take the first bucket
/// as <c>{2}</c>, the others the row limit. The bucket expression and step come from <see cref="SalesGroups"/> constants only, never from input.
/// </summary>
internal static class SalesSql
{
    public const string Totals = """
        WITH s AS (SELECT sum(total) AS sales, count(*) AS orders, sum(door_count) AS doors
                   FROM sales.orders WHERE status <> 'cancelled' AND order_date BETWEEN {0}::date AND {1}::date),
             c AS (SELECT sum(p.amount) AS collected
                   FROM sales.order_payments p JOIN sales.orders o ON o.id = p.order_id
                   WHERE o.status <> 'cancelled' AND p.paid_on BETWEEN {0}::date AND {1}::date)
        SELECT COALESCE(s.sales, 0) AS sales, COALESCE(c.collected, 0) AS collected, s.orders::int AS orders, COALESCE(s.doors, 0)::int AS doors
        FROM s, c
        """;

    public const string ByDoorType = """
        SELECT p.type AS key, COALESCE(l.name_ar, p.type) AS label, sum(i.qty * i.unit_price) AS sales, NULL::numeric AS collected,
               count(DISTINCT o.id)::int AS orders, NULL::int AS doors, sum(i.qty)::numeric AS qty
        FROM sales.order_items i
        JOIN sales.orders o ON o.id = i.order_id
        JOIN catalog.products p ON p.id = i.product_id
        LEFT JOIN masterdata.lookups l ON l.kind = 'door-type' AND l.code = p.type
        WHERE o.status <> 'cancelled' AND o.order_date BETWEEN {0}::date AND {1}::date
        GROUP BY p.type, l.name_ar
        ORDER BY sum(i.qty * i.unit_price) DESC, p.type
        LIMIT {2}
        """;

    public const string ByProduct = """
        SELECT p.id::text AS key, p.name AS label, sum(i.qty * i.unit_price) AS sales, NULL::numeric AS collected,
               count(DISTINCT o.id)::int AS orders, NULL::int AS doors, sum(i.qty)::numeric AS qty
        FROM sales.order_items i
        JOIN sales.orders o ON o.id = i.order_id
        JOIN catalog.products p ON p.id = i.product_id
        WHERE o.status <> 'cancelled' AND o.order_date BETWEEN {0}::date AND {1}::date
        GROUP BY p.id, p.name
        ORDER BY sum(i.qty * i.unit_price) DESC, p.name
        LIMIT {2}
        """;

    public const string ByCustomer = """
        WITH s AS (SELECT customer_id, sum(total) AS sales, count(*) AS orders, sum(door_count) AS doors
                   FROM sales.orders WHERE status <> 'cancelled' AND order_date BETWEEN {0}::date AND {1}::date
                   GROUP BY customer_id),
             c AS (SELECT o.customer_id, sum(p.amount) AS collected
                   FROM sales.order_payments p JOIN sales.orders o ON o.id = p.order_id
                   WHERE o.status <> 'cancelled' AND p.paid_on BETWEEN {0}::date AND {1}::date
                   GROUP BY o.customer_id)
        SELECT s.customer_id::text AS key, cu.name AS label, s.sales AS sales, COALESCE(c.collected, 0) AS collected,
               s.orders::int AS orders, s.doors::int AS doors, NULL::numeric AS qty
        FROM s JOIN crm.customers cu ON cu.id = s.customer_id LEFT JOIN c ON c.customer_id = s.customer_id
        ORDER BY s.sales DESC, cu.name
        LIMIT {2}
        """;

    /// <summary>Every bucket from <c>{2}</c> to <c>{1}</c>, empty ones as zeros.</summary>
    public static string ByTime(string group)
    {
        var (step, label) = group switch
        {
            SalesGroups.Week => ("7 days", "YYYY-MM-DD"),
            SalesGroups.Month => ("1 month", "YYYY-MM"),
            _ => ("1 day", "YYYY-MM-DD"),
        };

        return $$"""
            WITH b AS (SELECT generate_series({2}::date, {1}::date, interval '{{step}}')::date AS k),
                 s AS (SELECT {{Bucket(group, "order_date")}} AS k, sum(total) AS sales, count(*) AS orders, sum(door_count) AS doors
                       FROM sales.orders WHERE status <> 'cancelled' AND order_date BETWEEN {0}::date AND {1}::date GROUP BY 1),
                 c AS (SELECT {{Bucket(group, "p.paid_on")}} AS k, sum(p.amount) AS collected
                       FROM sales.order_payments p JOIN sales.orders o ON o.id = p.order_id
                       WHERE o.status <> 'cancelled' AND p.paid_on BETWEEN {0}::date AND {1}::date GROUP BY 1)
            SELECT to_char(b.k, 'YYYY-MM-DD') AS key, to_char(b.k, '{{label}}') AS label, COALESCE(s.sales, 0) AS sales, COALESCE(c.collected, 0) AS collected,
                   COALESCE(s.orders, 0)::int AS orders, COALESCE(s.doors, 0)::int AS doors, NULL::numeric AS qty
            FROM b LEFT JOIN s ON s.k = b.k LEFT JOIN c ON c.k = b.k
            ORDER BY b.k
            """;
    }

    private static string Bucket(string group, string column) => group switch
    {
        SalesGroups.Week => $"({column} - extract(dow FROM {column})::int)",
        SalesGroups.Month => $"date_trunc('month', {column})::date",
        _ => column,
    };
}
