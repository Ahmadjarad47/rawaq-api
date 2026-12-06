using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.CostProfiles.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Queries.GetCostProfile;

internal sealed class GetCostProfileQueryHandler(IApplicationDbContext db) : IQueryHandler<GetCostProfileQuery, CostProfileResponse>
{
    public async ValueTask<Result<CostProfileResponse>> Handle(GetCostProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await db.CostProfiles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == query.ProductId, cancellationToken);
        return profile is null ? CostProfileErrors.NotFound : profile.ToResponse();
    }
}
