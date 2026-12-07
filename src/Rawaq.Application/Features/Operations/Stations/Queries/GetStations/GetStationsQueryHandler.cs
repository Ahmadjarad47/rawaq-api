using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Operations.Stations.Queries.GetStations;

internal sealed class GetStationsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStationsQuery, IReadOnlyList<StationResponse>>
{
    public async ValueTask<Result<IReadOnlyList<StationResponse>>> Handle(GetStationsQuery query, CancellationToken cancellationToken)
    {
        var stations = await db.Stations.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<StationResponse>>([.. stations.Select(StationResponse.From)]);
    }
}
