using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>Source <c>surveys</c> for a team delete (spec 21): every survey of the team counts (index <c>ix_surveys_team_visit</c>).</summary>
internal sealed class SurveysPerTeamCounter(IApplicationDbContext db) : IUsageCounter<Team>
{
    public string Source => "surveys";

    public Task<int> CountAsync(Team target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Surveys.CountAsync(s => s.TeamId == id, cancellationToken);
    }
}
