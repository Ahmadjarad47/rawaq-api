using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.SetPermissionOverride;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.SetPermissionOverride;

internal sealed class SetPermissionOverrideEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("users/{id:guid}/permission-overrides", async (Guid id, SetPermissionOverrideRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new SetPermissionOverrideCommand(id, r.Perm, r.State, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.UsersApprove)
            .WithTags(IdentityTags.Users)
            .WithSummary("استثناء صلاحية لمستخدم (If-Match): inherit يمسح، allow يضيف، deny يسحب. لا يتجاوز صلاحيات المنفّذ");
}
