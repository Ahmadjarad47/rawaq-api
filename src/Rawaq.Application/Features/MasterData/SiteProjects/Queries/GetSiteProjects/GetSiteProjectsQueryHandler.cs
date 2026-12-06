using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.SiteProjects.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Queries.GetSiteProjects;

internal sealed class GetSiteProjectsQueryHandler(IApplicationDbContext db)
    : IQueryHandler<GetSiteProjectsQuery, IReadOnlyList<SiteProjectResponse>>
{
    public async ValueTask<Result<IReadOnlyList<SiteProjectResponse>>> Handle(GetSiteProjectsQuery query, CancellationToken cancellationToken)
    {
        var projects = db.SiteProjects.AsNoTracking();
        if (query.Active is { } active)
        {
            projects = projects.Where(p => p.Active == active);
        }

        IReadOnlyList<SiteProjectResponse> items = await projects
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(SiteProjectMapping.Projection)
            .ToListAsync(cancellationToken);
        return Result.Success(items);
    }
}
