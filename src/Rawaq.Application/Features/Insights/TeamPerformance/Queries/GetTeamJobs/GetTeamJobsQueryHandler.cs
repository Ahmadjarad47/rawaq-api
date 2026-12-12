using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamJobs;

internal sealed class GetTeamJobsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetTeamJobsQuery, PagedList<TeamJobItem>>
{
    public async ValueTask<Result<PagedList<TeamJobItem>>> Handle(GetTeamJobsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Teams.AsNoTracking().AnyAsync(t => t.Id == query.TeamId, cancellationToken))
        {
            return TeamErrors.NotFound;
        }

        if (!TeamPerformanceRules.IsRangeValid(query.From, query.To))
        {
            return TeamPerformanceErrors.RangeInvalid;
        }

        var page = await PagedList<TeamJobItem>.CreateAsync(TeamJobsQuery.Build(db, query.From, query.To, query.TeamId, null), new PageRequest(query.Page, query.PageSize), cancellationToken);
        return page with { Items = [.. page.Items.Select(TeamJobsQuery.WithOnTime)] };
    }
}
