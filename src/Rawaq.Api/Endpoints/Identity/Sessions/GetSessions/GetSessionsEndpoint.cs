using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Sessions.Queries.GetSessions;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Sessions.GetSessions;

internal sealed class GetSessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("sessions", async (Guid? userId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSessionsQuery(userId), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersView)
            .WithTags(IdentityTags.Sessions)
            .WithSummary("الجلسات النشطة لكل المستخدمين (أو لمستخدم بـ userId) مع اسم المستخدم");
}
