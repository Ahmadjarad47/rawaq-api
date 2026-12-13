using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveySheetPdf;

internal sealed class GetSurveySheetPdfQueryHandler(IApplicationDbContext db, IMasterDataReader master, IDocumentRenderer renderer) : IQueryHandler<GetSurveySheetPdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetSurveySheetPdfQuery query, CancellationToken cancellationToken)
    {
        if (DocumentLanguages.Parse(query.Lang) is not { IsSuccess: true } parsed)
        {
            return ExportErrors.InvalidLang;
        }

        var language = parsed.Value;
        var survey = await db.Surveys.AsNoTracking().Include(s => s.Openings).FirstOrDefaultAsync(s => s.Id == query.Id, cancellationToken);
        if (survey is null)
        {
            return SurveyErrors.NotFound;
        }

        if (survey.Status == SurveyStatus.Cancelled)
        {
            return SurveyErrors.Cancelled;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var arabic = language == DocumentLanguage.Ar;
        var limits = (await master.GetSettingsAsync(cancellationToken)).Sizes;
        var productIds = survey.Openings.Where(o => o.ProductId is not null).Select(o => o.ProductId!.Value).Distinct().ToList();
        var products = productIds.Count == 0
            ? []
            : await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.NameEn }).ToDictionaryAsync(p => p.Id, cancellationToken);
        var colors = (await master.GetLookupsAsync(LookupKinds.DoorColor, cancellationToken)).ToDictionary(c => c.Code, c => arabic ? c.Ar : c.En, StringComparer.Ordinal);
        var team = survey.TeamId is { } teamId
            ? await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => arabic ? t.Name : t.NameEn ?? t.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var surveyId = survey.Id;
        var quoteNos = await db.Quotes.AsNoTracking().Where(q => q.SurveyId == surveyId).OrderBy(q => q.No).Select(q => q.No).ToListAsync(cancellationToken);

        string? ProductName(Guid? id) => id is { } p && products.TryGetValue(p, out var product) ? (arabic ? product.Name : product.NameEn) : null;
        var openings = survey.Openings.OrderBy(o => o.Position).Select(o => new SurveySheetOpening(
            o.Position,
            o.Label,
            o.Width,
            o.Height,
            o.WallDepth,
            o.Direction,
            ProductName(o.ProductId),
            o.Color is { } c ? colors.GetValueOrDefault(c, c) : null,
            o.Qty,
            o.Notes,
            o.IsOutOfRange(limits))).ToList();
        var totals = openings.GroupBy(o => o.Product).Select(g => new SurveyProductTotal(g.Key, g.Sum(o => o.Qty)))
            .OrderBy(t => t.Product is null).ThenByDescending(t => t.Qty).ThenBy(t => t.Product, StringComparer.CurrentCulture).ToList();

        var document = new SurveySheetDocument(
            language, survey.No, survey.VisitDate, survey.Status, quoteNos, survey.ContactName, survey.Phone, survey.Address, survey.City, team, survey.Surveyor, survey.Notes,
            openings.Sum(o => o.Qty), openings, totals, settings.Company, settings.Contact);
        return new PdfFile($"{survey.No}.pdf", renderer.RenderSurveySheet(document));
    }
}
