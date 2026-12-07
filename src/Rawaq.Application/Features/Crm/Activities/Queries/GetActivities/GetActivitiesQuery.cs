using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Crm.Activities.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Activities.Queries.GetActivities;

/// <summary>
/// The activity log, newest first, by cursor. <c>Limit</c> is 20 by default (100 at most). <c>After</c> is the cursor of the last row of the
/// previous page (older rows); <c>Since</c> is the cursor of the newest row the client has (newer rows only, no next cursor); <c>Kind</c> filters.
/// Cached for 60 seconds under the tag <c>activities</c>.
/// </summary>
public sealed record GetActivitiesQuery(int? Limit, string? After, string? Since, ActivityKind? Kind) : ICachedQuery<CursorPage<ActivityItem>>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    public string CacheKey => CacheKeys.For(
        "crm", "activities", ("limit", Limit), ("after", After), ("since", Since), ("kind", Kind));

    public IReadOnlyCollection<string> Tags => ["activities"];

    public TimeSpan? Duration => TimeSpan.FromSeconds(60);
}
