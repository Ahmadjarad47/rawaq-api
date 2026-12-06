using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.PermissionCatalog.Queries.GetPermissions;

internal sealed class GetPermissionsQueryHandler : IQueryHandler<GetPermissionsQuery, PermissionCatalogResponse>
{
    public ValueTask<Result<PermissionCatalogResponse>> Handle(GetPermissionsQuery query, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Success(new PermissionCatalogResponse(Permissions.Modules, Permissions.Actions)));
}
