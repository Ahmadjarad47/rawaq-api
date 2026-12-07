using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>Source <c>jobs</c> for a team delete (spec 08 R13): the jobs of the team, whatever their status (index <c>ix_jobs_team_date</c>).</summary>
internal sealed class JobsPerTeamCounter(IApplicationDbContext db) : IUsageCounter<Team>
{
    public string Source => "jobs";

    public Task<int> CountAsync(Team target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Jobs.CountAsync(j => j.TeamId == id, cancellationToken);
    }
}
