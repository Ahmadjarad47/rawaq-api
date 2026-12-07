using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

/// <summary>
/// The public, anonymous input of the ETA engine (R14): material keys and aggregate figures only; no price, cost, customer name, order number or item name.
/// <c>Stock</c> and <c>MinStock</c> hold the tracked materials (R5, part 12: the active items that stand for an ETA key or appear in a BOM line of an active product, keyed by R4).
/// Part 12 adds the production calendar (<c>WorkingDays</c>, <c>HoursPerDay</c>), the <c>Planning</c> numbers, the supply <c>LeadDays</c> by material key and the <c>Boms</c> by product id.
/// </summary>
public sealed record EtaSnapshotResponse(
    string Today,
    IReadOnlyDictionary<string, decimal> Stock,
    IReadOnlyDictionary<string, decimal> MinStock,
    int OpenOrdersLoad,
    StationValuesResponse Stations,
    StationValuesResponse MinutesPerDoor,
    IReadOnlyList<short> WorkingDays,
    decimal HoursPerDay,
    PlanningSettings Planning,
    IReadOnlyDictionary<string, int> LeadDays,
    IReadOnlyDictionary<string, EtaBomResponse> Boms);
