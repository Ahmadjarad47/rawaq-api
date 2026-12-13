using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyCounts;

internal sealed class GetSurveyCountsQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetSurveyCountsQuery, SurveyCountsResponse>
{
    public async ValueTask<Result<SurveyCountsResponse>> Handle(GetSurveyCountsQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var groups = await db.Surveys.AsNoTracking()
            .GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, N = g.Count(), Today = g.Count(s => s.VisitDate == today) })
            .ToListAsync(cancellationToken);

        int CountOf(SurveyStatus status) => groups.Where(g => g.Status == status).Sum(g => g.N);
        var visitsToday = groups.Where(g => g.Status != SurveyStatus.Cancelled).Sum(g => g.Today);
        return new SurveyCountsResponse(
            groups.Sum(g => g.N), CountOf(SurveyStatus.Draft), CountOf(SurveyStatus.Submitted), CountOf(SurveyStatus.Converted), CountOf(SurveyStatus.Cancelled), visitsToday);
    }
}
