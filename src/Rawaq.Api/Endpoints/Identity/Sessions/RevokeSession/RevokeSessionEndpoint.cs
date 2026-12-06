using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Sessions.Commands.RevokeSession;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Sessions.RevokeSession;

internal sealed class RevokeSessionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("sessions/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RevokeSessionCommand(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Sessions)
            .WithSummary("إلغاء جلسة (ما بتقدر تلغي جلستك الحالية: استعمل تسجيل الخروج)");
}
