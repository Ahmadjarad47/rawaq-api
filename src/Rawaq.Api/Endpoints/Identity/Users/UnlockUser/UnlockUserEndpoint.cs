using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.UnlockUser;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.UnlockUser;

internal sealed class UnlockUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("users/{id:guid}/unlock", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UnlockUserCommand(id, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("فك قفل حساب مقفول (If-Match)");
}
