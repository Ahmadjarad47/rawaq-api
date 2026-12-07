using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Queries.GetStationById;

internal sealed class GetStationByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStationByIdQuery, StationResponse>
{
    public async ValueTask<Result<StationResponse>> Handle(GetStationByIdQuery query, CancellationToken cancellationToken)
    {
        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == query.Id, cancellationToken);
        return station is null ? StationErrors.NotFound : StationResponse.From(station);
    }
}
