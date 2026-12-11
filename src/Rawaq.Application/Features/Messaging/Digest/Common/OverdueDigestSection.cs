using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R19: active orders whose due date has passed (spec 09 definition of late). Loud: severity <c>bad</c>.</summary>
internal sealed class OverdueDigestSection(IRawSql sql) : IDigestSection
{
    public string Code => "overdue";

    public int Order => 10;

    public async Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct)
    {
        var rows = await sql.QueryAsync<OverdueRow>(
            """
            SELECT o.order_no AS "OrderNo", c.name AS "CustomerName", ({0}::date - o.due_date)::int AS "Days", count(*) OVER () AS "Total"
            FROM sales.orders o JOIN crm.customers c ON c.id = o.customer_id
            WHERE o.status IN ('pending', 'in-progress') AND o.due_date < {0}::date
            ORDER BY o.due_date, o.order_no LIMIT 3
            """,
            [day], ct);
        if (rows.Count == 0)
        {
            return null;
        }

        var lines = new List<LocalizedText> { new($"{rows[0].Total} طلب متأخر", $"{rows[0].Total} overdue orders") };
        lines.AddRange(rows.Select(r => new LocalizedText($"{r.OrderNo} — {r.CustomerName} (متأخر {r.Days} يوم)", $"{r.OrderNo} — {r.CustomerName} ({r.Days} days late)")));
        return new DigestBlock(Code, Order, new LocalizedText("طلبات متأخرة", "Overdue orders"), lines, "/admin/orders", NotificationSeverity.Bad);
    }
}
