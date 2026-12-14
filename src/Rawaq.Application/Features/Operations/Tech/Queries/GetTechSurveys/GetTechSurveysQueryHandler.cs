using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechSurveys;

internal sealed class GetTechSurveysQueryHandler(IApplicationDbContext db, TechScope scope, IClock clock) : IQueryHandler<GetTechSurveysQuery, TechSurveysResponse>
{
    public const int DaysBack = 60;
    public const int Max = 100;

    public async ValueTask<Result<TechSurveysResponse>> Handle(GetTechSurveysQuery query, CancellationToken cancellationToken)
    {
        var teams = await scope.TeamsAsync(cancellationToken);
        var me = scope.UserId;
        var since = clock.Today.AddDays(-DaysBack);
        var rows = await db.Surveys.AsNoTracking()
            .Where(s => (s.TeamId != null && teams.Contains(s.TeamId.Value)) || s.CreatedBy == me)
            .Where(s => s.Status != SurveyStatus.Cancelled && (s.Status == SurveyStatus.Draft || s.VisitDate >= since))
            .OrderByDescending(s => s.VisitDate).ThenByDescending(s => s.No)
            .Take(Max)
            .Select(s => new SurveyListRow(
                s.Id, s.No, s.ContactName, s.Phone, s.Address, s.VisitDate,
                db.Teams.Where(t => t.Id == s.TeamId).Select(t => t.Name).FirstOrDefault(),
                s.Surveyor, s.Status, s.Openings.Count, s.Openings.Sum(o => (int)o.Qty), s.Version))
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.Id).ToList();
        var quotes = (await db.Quotes.AsNoTracking().Where(q => q.SurveyId != null && ids.Contains(q.SurveyId.Value)).OrderBy(q => q.No)
                .Select(q => new { SurveyId = q.SurveyId!.Value, q.Id, q.No }).ToListAsync(cancellationToken))
            .ToLookup(q => q.SurveyId, q => new SurveyQuoteRef(q.Id, q.No));

        return new TechSurveysResponse([.. rows.Select(r => new SurveyListItem(
            r.Id, r.No, r.ContactName, r.Phone, r.Address, r.VisitDate, r.TeamName, r.Surveyor, r.Status, r.OpeningsCount, r.DoorCount, [.. quotes[r.Id]], r.Version))]);
    }
}
