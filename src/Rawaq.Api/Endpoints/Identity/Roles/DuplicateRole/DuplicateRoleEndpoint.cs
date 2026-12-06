using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Roles.Commands.DuplicateRole;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Roles.DuplicateRole;

internal sealed class DuplicateRoleEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("roles/{id:guid}/duplicate", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DuplicateRoleCommand(id), ct)).ToCreatedETagResult(response, x => x.Version, x => $"/api/v1/roles/{x.Id}"))
            .RequireAuthorization(Permissions.UsersApprove)
            .WithTags(IdentityTags.Roles)
            .WithSummary("نسخ دور: الاسم + (نسخة)، وليس دور نظام");
}
