using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Stations.Queries.GetStationById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Stations.GetStationById;

internal sealed class GetStationByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stations/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStationByIdQuery(id), ct)).ToETagResult(response, s => s.Version))
            .RequireAuthorization(Permissions.ProductionView)
            .WithTags(OperationsTags.Stations)
            .WithSummary("محطة واحدة (production.view، ETag)")
            .WithDescription("404 Station.NotFound.");
}
