using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnitById;

internal sealed class GetDoorUnitByIdQueryHandler(IApplicationDbContext db, IPublicSiteLinks links, IClock clock) : IQueryHandler<GetDoorUnitByIdQuery, DoorUnitResponse>
{
    public async ValueTask<Result<DoorUnitResponse>> Handle(GetDoorUnitByIdQuery query, CancellationToken cancellationToken) =>
        await DoorUnitReader.LoadAsync(db, links, clock, query.Id, cancellationToken) is { } unit ? unit : DoorUnitErrors.NotFound;
}
