using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetTeams;

/// <summary>The teams, by kind (<c>delivery</c> or <c>installation</c>) and active flag when given, in name order. Cached 5 minutes; evicted by team changes (tag <c>teams</c>).</summary>
public sealed record GetTeamsQuery(string? Kind, bool? Active) : ICachedQuery<IReadOnlyList<TeamResponse>>
{
    public static readonly IReadOnlyList<string> Kinds = ["delivery", "installation"];

    public string CacheKey => CacheKeys.For("operations", "teams:list", ("kind", Kind), ("active", Active));

    public IReadOnlyCollection<string> Tags => ["teams", "users"];

    public TimeSpan? Duration => null;
}
