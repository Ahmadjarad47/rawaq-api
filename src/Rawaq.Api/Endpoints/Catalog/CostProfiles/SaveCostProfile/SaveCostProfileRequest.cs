namespace Rawaq.Api.Endpoints.Catalog.CostProfiles.SaveCostProfile;

/// <summary>Costs per door in KWD (3 decimals) and the overhead percentage (0 to 500, 2 decimals).</summary>
public sealed record SaveCostProfileRequest(decimal MaterialCost, decimal LaborCost, decimal OverheadPct);
