namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>
/// The win/loss statements (spec 22 R14): the cohort is the quotes created from <c>{0}</c> to <c>{1}</c> (inclusive Kuwait days); <c>{2}</c> is today, for the expired count.
/// A won quote is <c>converted</c>, a lost one <c>lost</c>; open quotes do not enter the win rate.
/// </summary>
internal static class WinLossSql
{
    private const string Cohort = "(q.created_at AT TIME ZONE 'Asia/Kuwait')::date BETWEEN {0}::date AND {1}::date";

    public const string Totals = $$"""
        SELECT count(*)::int AS created,
               (count(*) FILTER (WHERE q.status = 'converted'))::int AS converted,
               (count(*) FILTER (WHERE q.status = 'lost'))::int AS lost,
               (count(*) FILTER (WHERE q.status IN ('new', 'contacted')))::int AS open,
               (count(*) FILTER (WHERE q.status IN ('new', 'contacted') AND q.source <> 'contact' AND q.valid_until < {2}::date))::int AS expired,
               COALESCE(sum(q.total) FILTER (WHERE q.status = 'converted'), 0) AS converted_value,
               COALESCE(sum(q.total) FILTER (WHERE q.status = 'lost'), 0) AS lost_value,
               avg(extract(epoch FROM (q.status_changed_at - q.created_at)) / 86400.0) FILTER (WHERE q.status = 'converted') AS avg_days
        FROM sales.quotes q
        WHERE {{Cohort}}
        """;

    public const string ByReason = $$"""
        SELECT COALESCE(q.lost_reason, 'unknown') AS code,
               COALESCE(l.name_ar, CASE WHEN q.lost_reason IS NULL THEN 'غير معروف' ELSE q.lost_reason END) AS ar,
               COALESCE(l.name_en, CASE WHEN q.lost_reason IS NULL THEN 'Unknown' ELSE q.lost_reason END) AS en,
               count(*)::int AS count, COALESCE(sum(q.total), 0) AS value
        FROM sales.quotes q
        LEFT JOIN masterdata.lookups l ON l.kind = 'lost-reason' AND l.code = q.lost_reason
        WHERE q.status = 'lost' AND {{Cohort}}
        GROUP BY q.lost_reason, l.name_ar, l.name_en
        ORDER BY count(*) DESC, COALESCE(q.lost_reason, 'unknown')
        """;

    public const string BySource = $$"""
        SELECT q.source AS key, count(*)::int AS created,
               (count(*) FILTER (WHERE q.status = 'converted'))::int AS converted,
               (count(*) FILTER (WHERE q.status = 'lost'))::int AS lost
        FROM sales.quotes q
        WHERE {{Cohort}}
        GROUP BY q.source
        ORDER BY q.source
        """;

    public const string ByMonth = $$"""
        SELECT to_char(date_trunc('month', (q.created_at AT TIME ZONE 'Asia/Kuwait')::date), 'YYYY-MM') AS key, count(*)::int AS created,
               (count(*) FILTER (WHERE q.status = 'converted'))::int AS converted,
               (count(*) FILTER (WHERE q.status = 'lost'))::int AS lost
        FROM sales.quotes q
        WHERE {{Cohort}}
        GROUP BY 1
        ORDER BY 1
        """;
}
