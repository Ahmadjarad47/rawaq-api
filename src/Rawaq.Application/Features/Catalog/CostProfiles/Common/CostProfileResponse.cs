namespace Rawaq.Application.Features.Catalog.CostProfiles.Common;

/// <summary>The cost profile of one product. <c>unitCost</c> = (material + labour) x (1 + overhead / 100).</summary>
public sealed record CostProfileResponse(
    Guid ProductId,
    decimal MaterialCost,
    decimal LaborCost,
    decimal OverheadPct,
    decimal UnitCost,
    uint Version);
