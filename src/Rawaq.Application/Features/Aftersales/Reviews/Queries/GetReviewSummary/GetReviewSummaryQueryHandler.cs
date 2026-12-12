using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewSummary;

internal sealed class GetReviewSummaryQueryHandler(IApplicationDbContext db) : IQueryHandler<GetReviewSummaryQuery, ReviewSummaryResponse>
{
    public async ValueTask<Result<ReviewSummaryResponse>> Handle(GetReviewSummaryQuery query, CancellationToken cancellationToken)
    {
        var start = query.From is { } from ? KuwaitDays.StartOf(from) : (DateTimeOffset?)null;
        var end = query.To is { } to ? KuwaitDays.EndOf(to) : (DateTimeOffset?)null;

        var submitted = db.Reviews.AsNoTracking().Where(r => r.Rating != null && r.SubmittedAt != null);
        var requested = db.Reviews.AsNoTracking().Where(r => r.RequestedAt != null);
        if (start is { } s)
        {
            submitted = submitted.Where(r => r.SubmittedAt >= s);
            requested = requested.Where(r => r.RequestedAt >= s);
        }

        if (end is { } e)
        {
            submitted = submitted.Where(r => r.SubmittedAt < e);
            requested = requested.Where(r => r.RequestedAt < e);
        }

        var stars = await submitted.GroupBy(r => r.Rating!.Value).Select(g => new { Rating = (int)g.Key, N = g.Count() }).ToListAsync(cancellationToken);
        var distribution = Enumerable.Range(1, 5).Select(star => stars.FirstOrDefault(x => x.Rating == star)?.N ?? 0).ToList();
        var count = distribution.Sum();
        decimal? average = count == 0 ? null : decimal.Round((decimal)Enumerable.Range(1, 5).Sum(star => star * distribution[star - 1]) / count, 2);

        var asked = await requested.CountAsync(cancellationToken);
        var answered = await requested.CountAsync(r => r.Rating != null, cancellationToken);
        var rate = asked == 0 ? 0m : decimal.Round((decimal)answered / asked, 3);

        var teams = await submitted.Where(r => r.TeamId != null).GroupBy(r => r.TeamId!.Value)
            .Select(g => new { TeamId = g.Key, N = g.Count(), Sum = g.Sum(r => (int)r.Rating!.Value) }).ToListAsync(cancellationToken);
        var ids = teams.Select(t => t.TeamId).ToList();
        var names = await db.Teams.AsNoTracking().Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var byTeam = teams
            .Select(t => new ReviewTeamSummary(t.TeamId, names.GetValueOrDefault(t.TeamId, string.Empty), t.N, decimal.Round((decimal)t.Sum / t.N, 2)))
            .OrderByDescending(t => t.Average).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();

        return new ReviewSummaryResponse(count, average, distribution, rate, byTeam);
    }
}
