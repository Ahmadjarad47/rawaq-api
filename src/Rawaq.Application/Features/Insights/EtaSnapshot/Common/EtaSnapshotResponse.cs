namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

/// <summary>
/// The public, anonymous input of the ETA engine (R14): material keys and aggregate figures only; no price, cost, customer name, order number or item name.
/// <c>Stock</c> and <c>MinStock</c> hold the tracked materials (the active items that stand for an ETA key). The fields the server has no source for
/// (<c>bomPerDoor</c>, <c>supplierLeadDays</c>, <c>defaultLeadDays</c>) stay constants of the front end.
/// </summary>
public sealed record EtaSnapshotResponse(
    string Today,
    IReadOnlyDictionary<string, decimal> Stock,
    IReadOnlyDictionary<string, decimal> MinStock,
    int OpenOrdersLoad,
    StationValuesResponse Stations,
    StationValuesResponse MinutesPerDoor);
