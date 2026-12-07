using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Stations.Commands.DeleteStation;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Stations.DeleteStation;

internal sealed class DeleteStationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("stations/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteStationCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.ProductionDelete)
            .WithTags(OperationsTags.Stations)
            .WithSummary("حذف محطة (production.delete، If-Match): لا شيء يشير إلى المحطة")
            .WithDescription("204. 404 Station.NotFound.");
}
