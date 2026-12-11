// The calls below are translated to SQL (LIKE), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveys;

internal sealed class GetSurveysQueryHandler(IApplicationDbContext db) : IQueryHandler<GetSurveysQuery, PagedList<SurveyListItem>>
{
    public async ValueTask<Result<PagedList<SurveyListItem>>> Handle(GetSurveysQuery query, CancellationToken cancellationToken)
    {
        var filter = query.Filter;
        var surveys = Sorted(Filtered(db.Surveys.AsNoTracking(), filter), filter.Sort);

        var page = await PagedList<SurveyListRow>.CreateAsync(
            surveys.Select(s => new SurveyListRow(
                s.Id,
                s.No,
                s.ContactName,
                s.Phone,
                s.Address,
                s.VisitDate,
                db.Teams.Where(t => t.Id == s.TeamId).Select(t => t.Name).FirstOrDefault(),
                s.Surveyor,
                s.Status,
                s.Openings.Count,
                s.Openings.Sum(o => (int)o.Qty),
                s.Version)),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken);

        var ids = page.Items.Select(r => r.Id).ToList();
        var quotes = ids.Count == 0
            ? Enumerable.Empty<SurveyQuoteRef>().ToLookup(_ => Guid.Empty)
            : (await db.Quotes.AsNoTracking().Where(q => q.SurveyId != null && ids.Contains(q.SurveyId.Value)).OrderBy(q => q.No)
                .Select(q => new { SurveyId = q.SurveyId!.Value, q.Id, q.No }).ToListAsync(cancellationToken))
                .ToLookup(q => q.SurveyId, q => new SurveyQuoteRef(q.Id, q.No));

        var items = page.Items.Select(r => new SurveyListItem(
            r.Id, r.No, r.ContactName, r.Phone, r.Address, r.VisitDate, r.TeamName, r.Surveyor, r.Status, r.OpeningsCount, r.DoorCount, [.. quotes[r.Id]], r.Version)).ToList();
        return new PagedList<SurveyListItem>(items, page.Page, page.PageSize, page.Total);
    }

    private static IQueryable<Survey> Filtered(IQueryable<Survey> surveys, SurveyFilter filter)
    {
        if (filter.Status is { Length: > 0 } status and not "all")
        {
            var wanted = Enum.Parse<SurveyStatus>(status, ignoreCase: true);
            surveys = surveys.Where(s => s.Status == wanted);
        }

        if (filter.TeamId is { } teamId)
        {
            surveys = surveys.Where(s => s.TeamId == teamId);
        }

        if (filter.CustomerId is { } customerId)
        {
            surveys = surveys.Where(s => s.CustomerId == customerId);
        }

        if (filter.From is { } from)
        {
            surveys = surveys.Where(s => s.VisitDate >= from);
        }

        if (filter.To is { } to)
        {
            surveys = surveys.Where(s => s.VisitDate <= to);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            var text = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            if (SearchPattern.PhoneContains(filter.Q) is { } digits)
            {
                surveys = surveys.Where(s =>
                    EF.Functions.Like(s.No.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(s.ContactName.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(s.Address.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(s, "PhoneDigits"), digits, SearchPattern.EscapeCharacter));
            }
            else
            {
                surveys = surveys.Where(s =>
                    EF.Functions.Like(s.No.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(s.ContactName.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(s.Address.ToLower(), text, SearchPattern.EscapeCharacter));
            }
        }

        return surveys;
    }

    private static IOrderedQueryable<Survey> Sorted(IQueryable<Survey> surveys, string? sort) => sort switch
    {
        "newest" => surveys.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id),
        _ => surveys.OrderByDescending(s => s.VisitDate).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id),
    };
}
