using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Queries.GetRoleById;

/// <summary>One role (cached by id, tag <c>roles:{id}</c>).</summary>
public sealed record GetRoleByIdQuery(Guid Id) : ICachedQuery<RoleResponse>
{
    public string CacheKey => CacheKeys.For("roles", "detail", ("id", Id));

    public IReadOnlyCollection<string> Tags => [$"roles:{Id}", "users"];

    public TimeSpan? Duration => null;
}
