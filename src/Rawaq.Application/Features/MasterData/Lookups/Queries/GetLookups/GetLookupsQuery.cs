using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;

namespace Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookups;

/// <summary>Lookups, optionally of one kind and/or by active state, in display order. Cached (tag <c>lookups</c>).</summary>
public sealed record GetLookupsQuery(string? Kind, bool? Active) : ICachedQuery<IReadOnlyList<LookupResponse>>
{
    public string CacheKey => CacheKeys.For("lookups", "list", ("kind", Kind), ("active", Active));

    public IReadOnlyCollection<string> Tags => ["lookups"];

    public TimeSpan? Duration => null;
}
