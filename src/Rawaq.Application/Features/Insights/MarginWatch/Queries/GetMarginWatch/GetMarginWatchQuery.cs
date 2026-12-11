using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Insights.MarginWatch.Common;

namespace Rawaq.Application.Features.Insights.MarginWatch.Queries.GetMarginWatch;

/// <summary>
/// The margin watch list (spec 23 section 5): the open quote lines and the order items in the measure stage whose margin is under the limit, with the material that caused each drop.
/// Computed live and cached 10 minutes; any change of the stock, the BOMs, the cost profiles, the quotes, the orders, the products or the settings drops it.
/// </summary>
public sealed record GetMarginWatchQuery(MarginWatchFilter Filter, int Page, int PageSize) : ICachedQuery<PagedList<MarginWatchRow>>, IMarginWatchFilterQuery
{
    public string CacheKey => CacheKeys.For(
        "insights",
        "margin-watch",
        ("kind", Filter.Kind),
        ("max", Filter.MaxMargin),
        ("sort", Filter.Sort),
        ("page", Page),
        ("size", PageSize));

    public IReadOnlyCollection<string> Tags => MarginWatchTags.All;

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
