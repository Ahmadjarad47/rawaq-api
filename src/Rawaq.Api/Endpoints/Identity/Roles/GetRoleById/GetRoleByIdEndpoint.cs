using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Roles.Queries.GetRoleById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Roles.GetRoleById;

internal sealed class GetRoleByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("roles/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetRoleByIdQuery(id), ct)).ToETagResult(response, r => r.Version))
            .RequireAuthorization(Permissions.UsersView)
            .WithTags(IdentityTags.Roles)
            .WithSummary("دور واحد (ETag)");
}
