using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Roles.Commands.CreateRole;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Roles.CreateRole;

internal sealed class CreateRoleEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("roles", async (CreateRoleRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateRoleCommand(r.Name, r.NameEn, r.Description, r.Color, r.Permissions ?? []), ct))
                    .ToCreatedETagResult(response, x => x.Version, x => $"/api/v1/roles/{x.Id}"))
            .RequireAuthorization(Permissions.UsersApprove)
            .WithTags(IdentityTags.Roles)
            .WithSummary("إنشاء دور (لا تمنح صلاحيات ليست معك)");
}
