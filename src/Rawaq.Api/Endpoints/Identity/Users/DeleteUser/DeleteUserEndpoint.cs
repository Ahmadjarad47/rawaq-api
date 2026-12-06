using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.DeleteUser;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.DeleteUser;

internal sealed class DeleteUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("users/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteUserCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersDelete)
            .WithTags(IdentityTags.Users)
            .WithSummary("أرشفة مستخدم (If-Match): يختفي من القوائم ولا يدخل، والبريد يرجع متاح");
}
