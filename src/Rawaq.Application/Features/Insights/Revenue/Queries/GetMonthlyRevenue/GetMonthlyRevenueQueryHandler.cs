using System.Globalization;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Revenue.Common;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Revenue.Queries.GetMonthlyRevenue;

/// <summary>One statement: <c>generate_series</c> of the months LEFT JOIN the two <c>GROUP BY</c> (sales by <c>order_date</c>, collected by <c>paid_on</c>, cancelled orders out), so an empty month is a zero.</summary>
internal sealed class GetMonthlyRevenueQueryHandler(IRawSql sql) : IQueryHandler<GetMonthlyRevenueQuery, IReadOnlyList<MonthPoint>>
{
    private const string Statement = """
        WITH m AS (SELECT generate_series({0}::date, {1}::date, interval '1 month')::date AS month),
             s AS (SELECT date_trunc('month', o.order_date)::date AS month, sum(o.total) AS v
                   FROM sales.orders o
                   WHERE o.status <> 'cancelled' AND o.order_date >= {0}::date AND o.order_date < {2}::date
                   GROUP BY 1),
             c AS (SELECT date_trunc('month', p.paid_on)::date AS month, sum(p.amount) AS v
                   FROM sales.order_payments p
                   JOIN sales.orders o ON o.id = p.order_id
                   WHERE o.status <> 'cancelled' AND p.paid_on >= {0}::date AND p.paid_on < {2}::date
                   GROUP BY 1)
        SELECT to_char(m.month, 'YYYY-MM') AS month, COALESCE(s.v, 0) AS sales, COALESCE(c.v, 0) AS collected
        FROM m LEFT JOIN s ON s.month = m.month LEFT JOIN c ON c.month = m.month
        ORDER BY m.month
        """;

    public async ValueTask<Result<IReadOnlyList<MonthPoint>>> Handle(GetMonthlyRevenueQuery query, CancellationToken cancellationToken)
    {
        var last = DateOnly.ParseExact(query.EndMonth + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var first = last.AddMonths(1 - query.Count);
        var rows = await sql.QueryAsync<MonthRow>(Statement, [first, last, last.AddMonths(1)], cancellationToken);
        return Result.Success<IReadOnlyList<MonthPoint>>([.. rows.Select(r => new MonthPoint(r.Month, Money.Round(r.Sales), Money.Round(r.Collected)))]);
    }
}
