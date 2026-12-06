using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Roles.Commands.DeleteRole;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Roles.DeleteRole;

internal sealed class DeleteRoleEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("roles/{id:guid}", async (Guid id, Guid? reassignTo, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteRoleCommand(id, reassignTo, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersApprove)
            .WithTags(IdentityTags.Roles)
            .WithSummary("حذف دور (If-Match). إذا عليه أعضاء لازم reassignTo لدور تاني، وبينتقلوا بنفس المعاملة");
}
