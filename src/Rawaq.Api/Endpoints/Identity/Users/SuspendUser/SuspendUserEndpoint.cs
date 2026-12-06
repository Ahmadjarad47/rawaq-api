using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.SuspendUser;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.SuspendUser;

internal sealed class SuspendUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("users/{id:guid}/suspend", async (Guid id, SuspendUserRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new SuspendUserCommand(id, r.Reason, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("إيقاف مستخدم بسبب (If-Match): يلغي كل جلساته فوراً");
}
