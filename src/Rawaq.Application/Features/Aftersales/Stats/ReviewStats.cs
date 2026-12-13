using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Time;

namespace Rawaq.Application.Features.Aftersales.Stats;

/// <summary>
/// <see cref="IReviewStats"/> (spec 25 section 2.3): one grouped query over the submitted reviews (submitted, approved and hidden: hiding is for the public site, not for measuring) whose Kuwait submission day is in the
/// period and that have a team; the average is rounded to two decimals. Teams with no review are left out.
/// </summary>
internal sealed class ReviewStats(IApplicationDbContext db) : IReviewStats
{
    public async Task<IReadOnlyList<TeamReviewStats>> ForTeamsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var start = KuwaitDays.StartOf(from);
        var end = KuwaitDays.EndOf(to);
        var rows = await db.Reviews.AsNoTracking()
            .Where(r => r.TeamId != null && r.Rating != null && r.SubmittedAt != null && r.SubmittedAt >= start && r.SubmittedAt < end)
            .GroupBy(r => r.TeamId!.Value)
            .Select(g => new { TeamId = g.Key, N = g.Count(), Sum = g.Sum(r => (int)r.Rating!.Value) })
            .ToListAsync(cancellationToken);
        return [.. rows.OrderBy(r => r.TeamId).Select(r => new TeamReviewStats(r.TeamId, r.N, decimal.Round((decimal)r.Sum / r.N, 2)))];
    }
}
