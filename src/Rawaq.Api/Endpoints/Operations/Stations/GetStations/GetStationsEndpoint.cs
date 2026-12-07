using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Stations.Queries.GetStations;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Stations.GetStations;

internal sealed class GetStationsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stations", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetStationsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.ProductionView)
            .WithTags(OperationsTags.Stations)
            .WithSummary("محطات الإنتاج بترتيب العرض (production.view)")
            .WithDescription("كل صف: id, name, nameEn, kind (cutting|assembly|finishing|packing), doorsPerDay, active, sortOrder, version. مخزّنة 5 دقائق.");
}
