using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.EtaSnapshot.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Insights.EtaSnapshot.Queries.GetEtaSnapshot;

/// <summary>
/// R14 to R17 and R4 to R8 of part 12: small statements (the tracked materials, the weighted open-order load, the capacity of each station kind, the average minutes per step). Nothing but material keys and totals
/// leaves the database. The weights are the front end <c>QUEUE_WEIGHT_BY_STAGE</c> (stage 0: 1, stage 1: 0.5) and the defaults the engine constants (<c>DEFAULT_STATIONS</c>, <c>DEFAULT_MINUTES</c>).
/// </summary>
internal sealed class GetEtaSnapshotQueryHandler(IRawSql sql, IApplicationDbContext db) : IQueryHandler<GetEtaSnapshotQuery, EtaSnapshotResponse>
{
    private const string Materials = """
        SELECT COALESCE(i.material_key, i.id::text) AS material_key, i.qty AS qty, i.min_qty AS min_qty, i.lead_days AS lead_days
        FROM inventory.stock_items i
        WHERE i.active AND (i.material_key IS NOT NULL OR EXISTS (
            SELECT 1 FROM catalog.bom_lines l JOIN catalog.products p ON p.id = l.product_id WHERE l.stock_item_id = i.id AND p.active))
        """;

    private const string Boms = """
        SELECT b.product_id AS product_id, p.width AS ref_width, p.height AS ref_height,
               b.cutting_min AS cutting, b.assembly_min AS assembly, b.finishing_min AS finishing, b.packing_min AS packing
        FROM catalog.boms b JOIN catalog.products p ON p.id = b.product_id WHERE p.active ORDER BY b.product_id
        """;

    private const string BomLines = """
        SELECT l.product_id AS product_id, COALESCE(i.material_key, i.id::text) AS material_key,
               round(l.qty_per_door * (1 + l.waste_pct / 100), 4) AS qty, l.color AS color, l.scales_with_area AS scales_with_area
        FROM catalog.bom_lines l
        JOIN catalog.products p ON p.id = l.product_id
        JOIN inventory.stock_items i ON i.id = l.stock_item_id
        WHERE p.active AND i.active ORDER BY l.product_id, l.line_no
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
        var boms = await sql.QueryAsync<BomRow>(Boms, [], cancellationToken);
        var bomLines = (await sql.QueryAsync<BomLineRow>(BomLines, [], cancellationToken)).ToLookup(l => l.ProductId);

        // R8: the production calendar and the planning numbers of the settings document.
        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var ordered = materials.OrderBy(m => m.MaterialKey, StringComparer.Ordinal).ToList();

        return new EtaSnapshotResponse(
            query.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ordered.ToDictionary(m => m.MaterialKey, m => m.Qty),
            ordered.ToDictionary(m => m.MaterialKey, m => m.MinQty),
            (int)Math.Round(load, MidpointRounding.AwayFromZero),
            new StationValuesResponse(Station(capacity, "cutting", 14), Station(capacity, "assembly", 10), Station(capacity, "finishing", 12), Station(capacity, "packing", 20)),
            new StationValuesResponse(Step(minutes.Cutting, 18), Step(minutes.Assembly, 40), Step(minutes.Finishing, 30), Step(minutes.Packing, 12)),
            settings is null ? [0, 1, 2, 3, 4] : [.. settings.WorkingDays],
            settings?.HoursPerDay ?? 8m,
            settings?.Planning ?? PlanningSettings.Defaults,
            ordered.Where(m => m.LeadDays is not null).ToDictionary(m => m.MaterialKey, m => m.LeadDays!.Value),
            boms.ToDictionary(
                b => b.ProductId.ToString(),
                b => new EtaBomResponse(
                    b.RefWidth,
                    b.RefHeight,
                    new StationValuesResponse(b.Cutting, b.Assembly, b.Finishing, b.Packing),
                    [.. bomLines[b.ProductId].Select(l => new EtaBomLineResponse(l.MaterialKey, l.Qty, l.Color, l.ScalesWithArea))])));
    }

    /// <summary>R16: the capacity of the active stations of a kind, or the engine default when the kind has none.</summary>
    private static decimal Station(Dictionary<string, long> capacity, string kind, int fallback) => capacity.TryGetValue(kind, out var doors) ? doors : fallback;

    /// <summary>R17: the average minutes of the step in the BOMs, rounded, or the engine default.</summary>
    private static decimal Step(decimal? average, int fallback) => average is { } minutes ? Math.Round(minutes, MidpointRounding.AwayFromZero) : fallback;
}
