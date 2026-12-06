using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.SetUserMfa;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.SetUserMfa;

internal sealed class SetUserMfaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("users/{id:guid}/mfa", async (Guid id, SetUserMfaRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new SetUserMfaCommand(id, r.Enabled, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("تفعيل أو إيقاف علم التحقق بخطوتين (If-Match). علم فقط، بدون تحقق TOTP");
}
