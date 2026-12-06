using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.ResetUserPassword;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.ResetUserPassword;

internal sealed class ResetUserPasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("users/{id:guid}/reset-password", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ResetUserPasswordCommand(id, version), ct)).ToETagResult(http.Response, r => r.Version))
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("إعادة تعيين كلمة السر (If-Match): كلمة مؤقتة تظهر مرة وحدة، ويُلغى كل جلسات الهدف");
}
