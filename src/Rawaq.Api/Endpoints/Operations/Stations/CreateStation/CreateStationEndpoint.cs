using Mediator;
using Rawaq.Api.Endpoints.Operations.Stations.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Stations.Commands.CreateStation;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Stations.CreateStation;

internal sealed class CreateStationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("stations", async (StationRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateStationCommand(r.Name, r.NameEn, r.Kind, r.DoorsPerDay, r.Active, r.SortOrder), ct))
                    .ToCreatedETagResult(response, s => s.Version, s => "/api/v1/stations/" + s.Id))
            .RequireAuthorization(Permissions.ProductionCreate)
            .WithTags(OperationsTags.Stations)
            .WithSummary("محطة إنتاج جديدة (production.create): name وkind وdoorsPerDay (1..1000) مطلوبة، active افتراضياً true، sortOrder افتراضياً آخر ترتيب")
            .WithDescription("400 Station.InvalidCapacity / NameInvalid / KindInvalid / SortOrderInvalid. 201 مع ETag.");
}
