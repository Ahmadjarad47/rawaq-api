using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookupById;

internal sealed class GetLookupByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetLookupByIdQuery, LookupResponse>
{
    public async ValueTask<Result<LookupResponse>> Handle(GetLookupByIdQuery query, CancellationToken cancellationToken)
    {
        var lookup = await db.Lookups.AsNoTracking().Where(l => l.Id == query.Id).Select(LookupMapping.Projection).FirstOrDefaultAsync(cancellationToken);
        return lookup is null ? LookupErrors.NotFound : lookup;
    }
}
