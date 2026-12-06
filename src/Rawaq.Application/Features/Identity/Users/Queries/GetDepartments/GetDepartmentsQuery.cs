using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetDepartments;

/// <summary>The distinct departments of the not archived users, sorted.</summary>
public sealed record GetDepartmentsQuery : ICachedQuery<IReadOnlyList<string>>
{
    public string CacheKey => CacheKeys.For("users", "departments");

    public IReadOnlyCollection<string> Tags => ["users"];

    public TimeSpan? Duration => null;
}
