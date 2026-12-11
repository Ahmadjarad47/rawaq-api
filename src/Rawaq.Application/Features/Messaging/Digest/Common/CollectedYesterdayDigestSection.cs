using System.Globalization;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R19: the payments received the day before (sum and number), cancelled orders left out like the dashboard does.</summary>
internal sealed class CollectedYesterdayDigestSection(IRawSql sql) : IDigestSection
{
    public string Code => "collected";

    public int Order => 20;

    public async Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct)
    {
        var rows = await sql.QueryAsync<CollectedRow>(
            """
            SELECT COALESCE(sum(p.amount), 0) AS "Total", count(*) AS "N"
            FROM sales.order_payments p JOIN sales.orders o ON o.id = p.order_id
            WHERE o.status <> 'cancelled' AND p.paid_on = {0}::date
            """,
            [day.AddDays(-1)], ct);
        if (rows.Count == 0 || rows[0].N == 0)
        {
            return null;
        }

        var total = rows[0].Total.ToString("0.000", CultureInfo.InvariantCulture);
        return new DigestBlock(
            Code, Order, new LocalizedText("المقبوض مبارح", "Collected yesterday"),
            [new LocalizedText($"{total} د.ك من {rows[0].N} دفعة", $"KWD {total} from {rows[0].N} payments")], "/admin/orders", NotificationSeverity.Info);
    }
}
