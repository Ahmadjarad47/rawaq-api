using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.PermissionCatalog.Queries.GetPermissions;

namespace Rawaq.Api.Endpoints.Identity.PermissionCatalog.GetPermissions;

internal sealed class GetPermissionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("permissions", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetPermissionsQuery(), ct)).ToHttpResult())
            .WithTags(IdentityTags.Permissions)
            .WithSummary("وحدات النظام والإجراءات بترتيب الواجهة (المفتاح module.action، 17 x 6)");
}
