using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;

namespace Rawaq.Application.Features.Operations.Stations.Queries.GetStations;

/// <summary>Every station in display order (stopped ones too, they are shown dimmed). Cached 5 minutes; evicted by station changes (tag <c>stations</c>).</summary>
public sealed record GetStationsQuery : ICachedQuery<IReadOnlyList<StationResponse>>
{
    public string CacheKey => CacheKeys.For("operations", "stations:list");

    public IReadOnlyCollection<string> Tags => ["stations"];

    public TimeSpan? Duration => null;
}
