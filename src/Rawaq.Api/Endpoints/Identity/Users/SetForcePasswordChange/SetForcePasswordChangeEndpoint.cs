using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.SetForcePasswordChange;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.SetForcePasswordChange;

internal sealed class SetForcePasswordChangeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("users/{id:guid}/force-password-change", async (Guid id, SetForcePasswordChangeRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new SetForcePasswordChangeCommand(id, r.Value, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("إجبار تغيير كلمة السر عند الدخول (If-Match)");
}
