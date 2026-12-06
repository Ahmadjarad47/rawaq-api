using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Roles.Queries.GetRoles;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Roles.GetRoles;

internal sealed class GetRolesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("roles", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetRolesQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersView)
            .WithTags(IdentityTags.Roles)
            .WithSummary("كل الأدوار مع صلاحياتها وعدد أعضائها");
}
