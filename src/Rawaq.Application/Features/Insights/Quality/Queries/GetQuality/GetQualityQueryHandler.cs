using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Application.Features.Insights.Quality.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Insights.Quality.Queries.GetQuality;

/// <summary>
/// The totals and the first-pass yield in one statement (<c>DISTINCT ON (order_id)</c> over <c>ix_inspections_order_date</c> picks the first inspection of each order), then the Pareto: the failed checks
/// grouped by item code on the partial index <c>ix_inspection_results_failed</c> (joined to the inspections only when a period narrows it). The labels come from the cached check-item lookups
/// (inactive items keep theirs, so old defects stay readable). <c>{0}</c> is the first day (or null) and <c>{1}</c> the last.
/// </summary>
internal sealed class GetQualityQueryHandler(IRawSql sql, IMasterDataReader masterData) : IQueryHandler<GetQualityQuery, QualityResponse>
{
    private const string Totals = """
        SELECT (SELECT count(*) FROM operations.inspections WHERE ({0}::date IS NULL OR inspection_date >= {0}::date) AND ({1}::date IS NULL OR inspection_date <= {1}::date)) AS total,
               (SELECT count(*) FROM operations.inspections WHERE outcome = 'pass' AND ({0}::date IS NULL OR inspection_date >= {0}::date) AND ({1}::date IS NULL OR inspection_date <= {1}::date)) AS passes,
               (SELECT count(*) FROM operations.inspections WHERE outcome = 'rework' AND ({0}::date IS NULL OR inspection_date >= {0}::date) AND ({1}::date IS NULL OR inspection_date <= {1}::date)) AS reworks,
               (SELECT count(*) FROM operations.inspections WHERE outcome = 'reject' AND ({0}::date IS NULL OR inspection_date >= {0}::date) AND ({1}::date IS NULL OR inspection_date <= {1}::date)) AS rejects,
               count(*) AS firsts,
               count(*) FILTER (WHERE f.outcome = 'pass') AS first_passes
        FROM (SELECT DISTINCT ON (order_id) order_id, outcome
              FROM operations.inspections
              WHERE ({0}::date IS NULL OR inspection_date >= {0}::date) AND ({1}::date IS NULL OR inspection_date <= {1}::date)
              ORDER BY order_id, inspection_date, id) f
        """;

    private const string ParetoAll = """
        SELECT item_code AS item_code, count(*) AS count FROM operations.inspection_results WHERE NOT pass GROUP BY item_code
        """;

    private const string ParetoPeriod = """
        SELECT r.item_code AS item_code, count(*) AS count
        FROM operations.inspection_results r
        JOIN operations.inspections i ON i.id = r.inspection_id
        WHERE NOT r.pass AND ({0}::date IS NULL OR i.inspection_date >= {0}::date) AND ({1}::date IS NULL OR i.inspection_date <= {1}::date)
        GROUP BY r.item_code
        """;

    public async ValueTask<Result<QualityResponse>> Handle(GetQualityQuery query, CancellationToken cancellationToken)
    {
        var totals = (await sql.QueryAsync<QualityTotalsRow>(Totals, [query.From, query.To], cancellationToken)).Single();
        var kpis = new QualityKpisResponse((int)totals.Total, Money.WholePercent(totals.FirstPasses, totals.Firsts), (int)totals.Rejects, (int)totals.Reworks, (int)totals.Passes);

        var counts = query.From is null && query.To is null
            ? await sql.QueryAsync<DefectCountRow>(ParetoAll, [], cancellationToken)
            : await sql.QueryAsync<DefectCountRow>(ParetoPeriod, [query.From, query.To], cancellationToken);
        var lookups = await masterData.GetLookupsAsync(LookupKinds.CheckItem, cancellationToken);
        var labels = lookups.Select((entry, index) => (Entry: entry, Index: index)).ToDictionary(x => x.Entry.Code, x => x);
        var max = Math.Max(1, counts.Count == 0 ? 1 : counts.Max(c => c.Count));
        var pareto = counts
            .OrderByDescending(c => c.Count)
            .ThenBy(c => labels.TryGetValue(c.ItemCode, out var x) ? x.Index : int.MaxValue)
            .ThenBy(c => c.ItemCode, StringComparer.Ordinal)
            .Select(c =>
            {
                var known = labels.TryGetValue(c.ItemCode, out var x);
                return new ParetoRowResponse(c.ItemCode, known ? x.Entry.Ar : c.ItemCode, known ? x.Entry.En : c.ItemCode, known ? x.Entry.Category : null, (int)c.Count, Money.WholePercent(c.Count, max));
            })
            .ToList();
        return new QualityResponse(kpis, pareto);
    }
}
