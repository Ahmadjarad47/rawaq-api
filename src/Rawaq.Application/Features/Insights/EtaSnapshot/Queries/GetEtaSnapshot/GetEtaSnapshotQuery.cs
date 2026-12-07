using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.EtaSnapshot.Common;

namespace Rawaq.Application.Features.Insights.EtaSnapshot.Queries.GetEtaSnapshot;

/// <summary>The sanitized ETA snapshot as of <c>Today</c> (Kuwait). Cached 60 seconds under <c>eta</c> only (a stock, order, station, BOM or settings change evicts it).</summary>
public sealed record GetEtaSnapshotQuery(DateOnly Today) : ICachedQuery<EtaSnapshotResponse>
{
    public string CacheKey => CacheKeys.For("insights", "public:eta:" + Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public IReadOnlyCollection<string> Tags => ["eta"];

    public TimeSpan? Duration => TimeSpan.FromSeconds(60);
}
