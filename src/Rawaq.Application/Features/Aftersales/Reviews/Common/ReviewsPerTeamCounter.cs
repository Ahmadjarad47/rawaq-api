using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>Source <c>reviews</c> for a team delete (spec 25 section 2.3): the reviews of the orders the team installed (index <c>ix_reviews_team_submitted</c>).</summary>
internal sealed class ReviewsPerTeamCounter(IApplicationDbContext db) : IUsageCounter<Team>
{
    public string Source => "reviews";

    public Task<int> CountAsync(Team target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Reviews.CountAsync(r => r.TeamId == id, cancellationToken);
    }
}
