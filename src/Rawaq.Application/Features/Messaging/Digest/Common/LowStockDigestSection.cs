using System.Globalization;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R19: active stock items at or under their minimum (levels <c>low</c> and <c>out</c> of spec 09), the empty ones first.</summary>
internal sealed class LowStockDigestSection(IRawSql sql) : IDigestSection
{
    public string Code => "low-stock";

    public int Order => 30;

    public async Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct)
    {
        var rows = await sql.QueryAsync<LowStockDigestRow>(
            """
            SELECT name AS "Name", qty AS "Qty", unit AS "Unit", count(*) OVER () AS "Total"
            FROM inventory.stock_items WHERE active AND qty <= min_qty
            ORDER BY (qty > 0), name, id LIMIT 3
            """,
            [], ct);
        if (rows.Count == 0)
        {
            return null;
        }

        var lines = new List<LocalizedText> { new($"{rows[0].Total} مادة ناقصة", $"{rows[0].Total} items low on stock") };
        lines.AddRange(rows.Select(r =>
        {
            var qty = r.Qty.ToString("0.###", CultureInfo.InvariantCulture);
            return new LocalizedText($"{r.Name}: {qty} {r.Unit}", $"{r.Name}: {qty} {r.Unit}");
        }));
        return new DigestBlock(Code, Order, new LocalizedText("مخزون ناقص", "Low stock"), lines, "/admin/stock", NotificationSeverity.Warn);
    }
}
