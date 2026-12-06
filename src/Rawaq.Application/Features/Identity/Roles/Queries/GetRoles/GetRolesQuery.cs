using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Queries.GetRoles;

/// <summary>Every role with its permissions and member count. Cached; evicted by role changes and by user changes (member counts).</summary>
public sealed record GetRolesQuery : ICachedQuery<IReadOnlyList<RoleResponse>>
{
    public string CacheKey => CacheKeys.For("roles", "list");

    public IReadOnlyCollection<string> Tags => ["roles", "users"];

    public TimeSpan? Duration => null;
}
