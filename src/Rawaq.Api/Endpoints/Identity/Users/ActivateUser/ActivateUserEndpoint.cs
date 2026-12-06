using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.ActivateUser;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.ActivateUser;

internal sealed class ActivateUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("users/{id:guid}/activate", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ActivateUserCommand(id, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("تفعيل حساب موقوف أو مقفول أو مدعو (If-Match)");
}
