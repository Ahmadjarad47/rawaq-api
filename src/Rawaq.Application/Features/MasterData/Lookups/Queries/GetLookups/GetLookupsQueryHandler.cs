using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookups;

internal sealed class GetLookupsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetLookupsQuery, IReadOnlyList<LookupResponse>>
{
    public async ValueTask<Result<IReadOnlyList<LookupResponse>>> Handle(GetLookupsQuery query, CancellationToken cancellationToken)
    {
        if (query.Kind is not null && !LookupKinds.IsKnown(query.Kind))
        {
            return LookupErrors.KindInvalid;
        }

        var lookups = db.Lookups.AsNoTracking();
        if (query.Kind is not null)
        {
            lookups = lookups.Where(l => l.Kind == query.Kind);
        }

        if (query.Active is { } active)
        {
            lookups = lookups.Where(l => l.Active == active);
        }

        IReadOnlyList<LookupResponse> items = await lookups
            .OrderBy(l => l.Kind).ThenBy(l => l.SortOrder).ThenBy(l => l.Code)
            .Select(LookupMapping.Projection)
            .ToListAsync(cancellationToken);
        return Result.Success(items);
    }
}
