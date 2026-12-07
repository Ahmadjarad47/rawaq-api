using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Teams.Commands.DeleteTeam;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.DeleteTeam;

internal sealed class DeleteTeamEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("teams/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteTeamCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryDelete)
            .WithTags(OperationsTags.Teams)
            .WithSummary("حذف فريق (delivery.delete، If-Match): الفريق الذي له مهام يُعطَّل ولا يُحذف")
            .WithDescription("409 Team.InUse مع usage:[{source:'jobs', n}].");
}
