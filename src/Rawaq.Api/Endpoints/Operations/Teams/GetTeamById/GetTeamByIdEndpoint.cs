using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Teams.Queries.GetTeamById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.GetTeamById;

internal sealed class GetTeamByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("teams/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTeamByIdQuery(id), ct)).ToETagResult(response, t => t.Version))
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Teams)
            .WithSummary("فريق واحد (delivery.view، ETag)")
            .WithDescription("404 Team.NotFound.");
}
