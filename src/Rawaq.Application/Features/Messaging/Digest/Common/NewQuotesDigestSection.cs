using System.Globalization;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R19: the quotes still <c>new</c>. Part 22 replaces this section with the follow-up one.</summary>
internal sealed class NewQuotesDigestSection(IRawSql sql) : IDigestSection
{
    public string Code => "new-quotes";

    public int Order => 50;

    public async Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct)
    {
        var rows = await sql.QueryAsync<NewQuotesRow>("""SELECT count(*) AS "N", COALESCE(sum(total), 0) AS "Total" FROM sales.quotes WHERE status = 'new'""", [], ct);
        if (rows.Count == 0 || rows[0].N == 0)
        {
            return null;
        }

        var total = rows[0].Total.ToString("0.000", CultureInfo.InvariantCulture);
        return new DigestBlock(
            Code, Order, new LocalizedText("عروض جديدة", "New quotes"),
            [new LocalizedText($"{rows[0].N} عرض جديد بقيمة {total} د.ك", $"{rows[0].N} new quotes worth KWD {total}")], "/admin/quotes", NotificationSeverity.Info);
    }
}
