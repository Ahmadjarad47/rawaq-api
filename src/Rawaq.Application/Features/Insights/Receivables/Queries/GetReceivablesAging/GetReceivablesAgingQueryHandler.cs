using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Application.Features.Insights.Receivables.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Receivables.Queries.GetReceivablesAging;

/// <summary>
/// One <c>GROUP BY</c> over the unpaid, not cancelled orders (the partial index <c>ix_orders_receivable</c>, an index-only scan); the age is <c>today - order_date</c> in days, never negative
/// (the front end <c>ageBucket</c>: b30 up to 30 days, b60 up to 60, b90 beyond). <c>{0}</c> is today.
/// </summary>
internal sealed class GetReceivablesAgingQueryHandler(IRawSql sql) : IQueryHandler<GetReceivablesAgingQuery, ReceivablesAgingResponse>
{
    private const string Statement = """
        SELECT a.customer_id AS customer_id, c.name AS customer_name, a.b30 AS b30, a.b60 AS b60, a.b90 AS b90, a.total AS total
        FROM (SELECT t.customer_id,
                     COALESCE(sum(t.due) FILTER (WHERE t.age <= 30), 0) AS b30,
                     COALESCE(sum(t.due) FILTER (WHERE t.age > 30 AND t.age <= 60), 0) AS b60,
                     COALESCE(sum(t.due) FILTER (WHERE t.age > 60), 0) AS b90,
                     sum(t.due) AS total
              FROM (SELECT customer_id, due, GREATEST(0, {0}::date - order_date) AS age
                    FROM sales.orders
                    WHERE status <> 'cancelled' AND due > 0.0005) t
              GROUP BY t.customer_id) a
        JOIN crm.customers c ON c.id = a.customer_id
        """;

    public async ValueTask<Result<ReceivablesAgingResponse>> Handle(GetReceivablesAgingQuery query, CancellationToken cancellationToken)
    {
        var rows = await sql.QueryAsync<AgingRow>(Statement, [query.Today], cancellationToken);
        var ordered = rows.OrderByDescending(r => r.Total).ThenBy(r => r.CustomerName, StringComparer.Ordinal).ToList();
        var response = ordered.Select(r => new AgingRowResponse(r.CustomerId, r.CustomerName, Money.Round(r.B30), Money.Round(r.B60), Money.Round(r.B90), Money.Round(r.Total))).ToList();
        var totals = new AgingTotalsResponse(Money.Round(ordered.Sum(r => r.B30)), Money.Round(ordered.Sum(r => r.B60)), Money.Round(ordered.Sum(r => r.B90)), Money.Round(ordered.Sum(r => r.Total)));
        return new ReceivablesAgingResponse(response, totals);
    }
}
