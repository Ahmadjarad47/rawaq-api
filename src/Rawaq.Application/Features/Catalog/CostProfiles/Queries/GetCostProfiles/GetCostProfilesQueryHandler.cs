using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Application.Features.Catalog.CostProfiles.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Queries.GetCostProfiles;

internal sealed class GetCostProfilesQueryHandler(IApplicationDbContext db, BomCosting costing)
    : IQueryHandler<GetCostProfilesQuery, IReadOnlyList<CostProfileRow>>
{
    public async ValueTask<Result<IReadOnlyList<CostProfileRow>>> Handle(GetCostProfilesQuery query, CancellationToken cancellationToken)
    {
        var products = db.Products.AsNoTracking();
        if (query.Active is { } active)
        {
            products = products.Where(p => p.Active == active);
        }

        // Every product, with or without a profile (left join): one query for the list.
        var rows = await (
                from p in products
                join c in db.CostProfiles.AsNoTracking() on p.Id equals c.Id into profiles
                from c in profiles.DefaultIfEmpty()
                orderby p.Type, p.Family, p.Price, p.Id
                select new
                {
                    p.Id,
                    p.Name,
                    p.NameEn,
                    p.Type,
                    p.Family,
                    p.Price,
                    p.Active,
                    HasProfile = c != null,
                    Material = c != null ? c.MaterialCost : 0m,
                    Labor = c != null ? c.LaborCost : 0m,
                    Overhead = c != null ? c.OverheadPct : 0m,
                    Version = c != null ? (uint?)c.Version : null,
                })
            .ToListAsync(cancellationToken);

        var bomCosts = await costing.MaterialCostsAsync(cancellationToken);
        IReadOnlyList<CostProfileRow> result =
        [
            .. rows.Select(r =>
            {
                var unit = CostProfile.UnitCostOf(r.Material, r.Labor, r.Overhead);
                var margin = CostProfile.MarginPct(r.Price, unit);
                return new CostProfileRow(
                    r.Id, r.Name, r.NameEn, r.Type, r.Family, r.Price, r.Active, r.HasProfile, r.Material, r.Labor, r.Overhead,
                    unit, r.Price - unit, margin, margin < CostProfile.LowMarginPct, bomCosts.TryGetValue(r.Id, out var bom) ? bom : null, r.Version);
            }),
        ];
        return Result.Success(result);
    }
}
