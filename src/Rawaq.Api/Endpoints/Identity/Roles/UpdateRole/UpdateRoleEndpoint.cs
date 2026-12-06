using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Roles.Commands.UpdateRole;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Roles.UpdateRole;

internal sealed class UpdateRoleEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("roles/{id:guid}", async (Guid id, UpdateRoleRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateRoleCommand(id, r.Name, r.NameEn, r.Description, r.Color, r.Permissions ?? [], version), ct))
                        .ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.UsersApprove)
            .WithTags(IdentityTags.Roles)
            .WithSummary("تعديل دور (If-Match). دور النظام: الاسم والوصف واللون فقط");
}
