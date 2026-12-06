using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.PermissionCatalog.Queries.GetPermissions;

/// <summary>The permission catalog in front end order: modules and actions (a key is <c>module.action</c>, 17 x 6 = 102).</summary>
public sealed record GetPermissionsQuery : ICachedQuery<PermissionCatalogResponse>
{
    public string CacheKey => CacheKeys.For("permissions", "catalog");

    public IReadOnlyCollection<string> Tags => ["permissions"];

    public TimeSpan? Duration => TimeSpan.FromHours(1);
}
