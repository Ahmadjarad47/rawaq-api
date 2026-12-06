using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;

namespace Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookupById;

/// <summary>One lookup (cached by id, tag <c>lookups:{id}</c>).</summary>
public sealed record GetLookupByIdQuery(Guid Id) : ICachedQuery<LookupResponse>
{
    public string CacheKey => CacheKeys.For("lookups", "detail", ("id", Id));

    public IReadOnlyCollection<string> Tags => [$"lookups:{Id}"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
