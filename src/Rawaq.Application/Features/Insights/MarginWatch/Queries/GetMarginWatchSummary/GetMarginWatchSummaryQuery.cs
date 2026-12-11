using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.MarginWatch.Common;

namespace Rawaq.Application.Features.Insights.MarginWatch.Queries.GetMarginWatchSummary;

/// <summary>The dashboard card of the margin watch (spec 23 section 5). Cached 10 minutes under the same tags as the list.</summary>
public sealed record GetMarginWatchSummaryQuery : ICachedQuery<MarginWatchSummaryResponse>
{
    public string CacheKey => "insights:margin-watch:summary";

    public IReadOnlyCollection<string> Tags => MarginWatchTags.All;

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
