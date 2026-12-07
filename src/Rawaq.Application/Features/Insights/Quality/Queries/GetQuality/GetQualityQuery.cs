using System.Globalization;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Quality.Common;

namespace Rawaq.Application.Features.Insights.Quality.Queries.GetQuality;

/// <summary>R11 and R12: the quality figures of the inspections between <c>From</c> and <c>To</c> (inclusive, on the inspection date; both optional). Cached 2 minutes under <c>reports</c>, <c>inspections</c> and <c>master-data</c> (the labels).</summary>
public sealed record GetQualityQuery(DateOnly? From, DateOnly? To) : ICachedQuery<QualityResponse>
{
    public string CacheKey => CacheKeys.For("insights", "quality",
        ("from", From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("to", To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    public IReadOnlyCollection<string> Tags => ["reports", "inspections", "master-data"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(2);
}
