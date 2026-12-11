using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R19: the delivery and installation jobs of the day (failed ones left out), by kind.</summary>
internal sealed class TodayJobsDigestSection(IRawSql sql) : IDigestSection
{
    public string Code => "jobs";

    public int Order => 40;

    public async Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct)
    {
        var rows = await sql.QueryAsync<JobsDigestRow>(
            """
            SELECT kind AS "Kind", count(*) AS "N" FROM operations.jobs
            WHERE job_date = {0}::date AND status <> 'failed' GROUP BY kind ORDER BY kind
            """,
            [day], ct);
        if (rows.Count == 0)
        {
            return null;
        }

        var lines = rows.Select(r => r.Kind == "installation"
            ? new LocalizedText($"تركيب: {r.N}", $"Installation: {r.N}")
            : new LocalizedText($"توصيل: {r.N}", $"Delivery: {r.N}")).ToList();
        return new DigestBlock(Code, Order, new LocalizedText("مهام اليوم", "Today's jobs"), lines, "/admin/delivery", NotificationSeverity.Info);
    }
}
