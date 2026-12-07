using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Crm.Activities.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Activities.Queries.GetActivities;

internal sealed class GetActivitiesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetActivitiesQuery, CursorPage<ActivityItem>>
{
    public async ValueTask<Result<CursorPage<ActivityItem>>> Handle(GetActivitiesQuery query, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(query.Limit ?? GetActivitiesQuery.DefaultLimit, 1, GetActivitiesQuery.MaxLimit);
        IQueryable<Activity> activities = db.Activities.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Kind) && Enum.TryParse<ActivityKind>(query.Kind, ignoreCase: true, out var kind))
        {
            activities = activities.Where(a => a.Kind == kind);
        }

        var page = string.IsNullOrEmpty(query.Since)
            ? await activities.ToCursorPageAsync(query.After, limit, a => a.At, a => a.Id, cancellationToken)
            : await activities.ToNewerPageAsync(query.Since, limit, a => a.At, a => a.Id, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        return new CursorPage<ActivityItem>([.. page.Value.Items.Select(a => a.ToItem())], page.Value.NextCursor, page.Value.HasMore);
    }
}
