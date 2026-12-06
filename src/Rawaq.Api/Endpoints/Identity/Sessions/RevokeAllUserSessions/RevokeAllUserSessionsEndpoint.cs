using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Sessions.Commands.RevokeAllUserSessions;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Sessions.RevokeAllUserSessions;

internal sealed class RevokeAllUserSessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("users/{id:guid}/sessions/revoke-all", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RevokeAllUserSessionsCommand(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Sessions)
            .WithSummary("إلغاء كل جلسات مستخدم ما عدا جلستك الحالية: يرجع {revoked: n}");
}
