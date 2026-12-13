using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>
/// Reads a survey as the API shows it: the openings with the product names, the team name, the number of the site-request quote, the quotes it became and the out-of-range flag of every opening (against
/// the size limits of the settings). No tracking, so it also sees what the caller just saved in the same transaction.
/// </summary>
internal static class SurveyReader
{
    public static async Task<SurveyResponse?> LoadAsync(IApplicationDbContext db, IMasterDataReader master, Guid id, CancellationToken cancellationToken)
    {
        var survey = await db.Surveys.AsNoTracking().Include(s => s.Openings).FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        return survey is null ? null : await ToResponseAsync(db, master, survey, cancellationToken);
    }

    /// <summary>Needs the openings loaded.</summary>
    public static async Task<SurveyResponse> ToResponseAsync(IApplicationDbContext db, IMasterDataReader master, Survey survey, CancellationToken cancellationToken)
    {
        var limits = (await master.GetSettingsAsync(cancellationToken)).Sizes;
        var productIds = survey.Openings.Where(o => o.ProductId is not null).Select(o => o.ProductId!.Value).Distinct().ToList();
        var products = productIds.Count == 0
            ? []
            : await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.NameEn }).ToDictionaryAsync(p => p.Id, cancellationToken);

        var teamName = survey.TeamId is { } teamId
            ? await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => t.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var quoteNo = survey.QuoteId is { } quoteId
            ? await db.Quotes.AsNoTracking().Where(q => q.Id == quoteId).Select(q => q.No).FirstOrDefaultAsync(cancellationToken)
            : null;
        var surveyId = survey.Id;
        var quotes = await db.Quotes.AsNoTracking().Where(q => q.SurveyId == surveyId).OrderBy(q => q.No).Select(q => new SurveyQuoteRef(q.Id, q.No)).ToListAsync(cancellationToken);

        var openings = survey.Openings.OrderBy(o => o.Position).Select(o => new SurveyOpeningResponse(
            o.Id,
            o.ClientId,
            o.Position,
            o.Label,
            o.Width,
            o.Height,
            o.WallDepth,
            o.Direction,
            o.ProductId,
            o.ProductId is { } p && products.TryGetValue(p, out var product) ? product.Name : null,
            o.ProductId is { } p2 && products.TryGetValue(p2, out var product2) ? product2.NameEn : null,
            o.Color,
            o.AccessoryCodes,
            o.Qty,
            o.Notes,
            o.IsOutOfRange(limits))).ToList();

        return new SurveyResponse(
            survey.Id,
            survey.ClientId,
            survey.No,
            survey.CustomerId,
            survey.QuoteId,
            quoteNo,
            survey.ContactName,
            survey.Phone,
            survey.Address,
            survey.City,
            survey.VisitDate,
            survey.TeamId,
            teamName,
            survey.Surveyor,
            survey.Status,
            survey.SubmittedAt,
            survey.ConvertedAt,
            survey.CancelledAt,
            survey.Notes,
            openings.Count,
            openings.Sum(o => o.Qty),
            openings,
            quotes,
            survey.CreatedAt,
            survey.UpdatedAt,
            survey.Version);
    }
}
