using System.Globalization;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.EtaSnapshot.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.EtaSnapshot.Queries.GetEtaSnapshot;

/// <summary>
/// R14 to R17: four small statements (the tracked materials, the weighted open-order load, the capacity of each station kind, the average minutes per step). Nothing but material keys and totals
/// leaves the database. The weights are the front end <c>QUEUE_WEIGHT_BY_STAGE</c> (stage 0: 1, stage 1: 0.5) and the defaults the engine constants (<c>DEFAULT_STATIONS</c>, <c>DEFAULT_MINUTES</c>).
/// </summary>
internal sealed class GetEtaSnapshotQueryHandler(IRawSql sql) : IQueryHandler<GetEtaSnapshotQuery, EtaSnapshotResponse>
{
    private const string Materials = """
        SELECT material_key AS material_key, qty AS qty, min_qty AS min_qty FROM inventory.stock_items WHERE active AND material_key IS NOT NULL
        """;

    private const string Load = """
        SELECT COALESCE(sum(door_count * CASE stage WHEN 0 THEN 1.0 WHEN 1 THEN 0.5 ELSE 0 END), 0) AS load
        FROM sales.orders WHERE status IN ('pending', 'in-progress') AND stage IN (0, 1)
        """;

    private const string Capacity = """
        SELECT kind AS kind, sum(doors_per_day) AS doors_per_day FROM operations.stations WHERE active GROUP BY kind
        """;

    private const string Minutes = """
        SELECT avg(b.cutting_min) FILTER (WHERE b.cutting_min > 0) AS cutting,
               avg(b.assembly_min) FILTER (WHERE b.assembly_min > 0) AS assembly,
               avg(b.finishing_min) FILTER (WHERE b.finishing_min > 0) AS finishing,
               avg(b.packing_min) FILTER (WHERE b.packing_min > 0) AS packing
        FROM catalog.boms b JOIN catalog.products p ON p.id = b.product_id WHERE p.active
        """;

    public async ValueTask<Result<EtaSnapshotResponse>> Handle(GetEtaSnapshotQuery query, CancellationToken cancellationToken)
    {
        var materials = await sql.QueryAsync<MaterialRow>(Materials, [], cancellationToken);
        var load = (await sql.QueryAsync<LoadRow>(Load, [], cancellationToken)).Single().Load;
        var capacity = (await sql.QueryAsync<CapacityRow>(Capacity, [], cancellationToken)).ToDictionary(r => r.Kind, r => r.DoorsPerDay);
        var minutes = (await sql.QueryAsync<MinutesRow>(Minutes, [], cancellationToken)).Single();

        return new EtaSnapshotResponse(
            query.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            materials.OrderBy(m => m.MaterialKey, StringComparer.Ordinal).ToDictionary(m => m.MaterialKey, m => m.Qty),
            materials.OrderBy(m => m.MaterialKey, StringComparer.Ordinal).ToDictionary(m => m.MaterialKey, m => m.MinQty),
            (int)Math.Round(load, MidpointRounding.AwayFromZero),
            new StationValuesResponse(Station(capacity, "cutting", 14), Station(capacity, "assembly", 10), Station(capacity, "finishing", 12), Station(capacity, "packing", 20)),
            new StationValuesResponse(Step(minutes.Cutting, 18), Step(minutes.Assembly, 40), Step(minutes.Finishing, 30), Step(minutes.Packing, 12)));
    }

    /// <summary>R16: the capacity of the active stations of a kind, or the engine default when the kind has none.</summary>
    private static decimal Station(Dictionary<string, long> capacity, string kind, int fallback) => capacity.TryGetValue(kind, out var doors) ? doors : fallback;

    /// <summary>R17: the average minutes of the step in the BOMs, rounded, or the engine default.</summary>
    private static decimal Step(decimal? average, int fallback) => average is { } minutes ? Math.Round(minutes, MidpointRounding.AwayFromZero) : fallback;
}
