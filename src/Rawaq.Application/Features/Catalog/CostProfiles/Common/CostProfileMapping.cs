using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Common;

internal static class CostProfileMapping
{
    public static CostProfileResponse ToResponse(this CostProfile c) =>
        new(c.ProductId, c.MaterialCost, c.LaborCost, c.OverheadPct, c.UnitCost, c.Version);
}
