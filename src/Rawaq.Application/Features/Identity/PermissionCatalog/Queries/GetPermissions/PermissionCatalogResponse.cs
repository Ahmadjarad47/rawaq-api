namespace Rawaq.Application.Features.Identity.PermissionCatalog.Queries.GetPermissions;

public sealed record PermissionCatalogResponse(IReadOnlyList<string> Modules, IReadOnlyList<string> Actions);
