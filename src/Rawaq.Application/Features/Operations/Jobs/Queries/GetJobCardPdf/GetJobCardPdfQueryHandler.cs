using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobCardPdf;

internal sealed class GetJobCardPdfQueryHandler(IApplicationDbContext db, JobCardLoader loader, IDocumentRenderer renderer) : IQueryHandler<GetJobCardPdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetJobCardPdfQuery query, CancellationToken cancellationToken)
    {
        if (DocumentLanguages.Parse(query.Lang) is not { IsSuccess: true } parsed)
        {
            return ExportErrors.InvalidLang;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var cards = await loader.LoadAsync([query.Id], parsed.Value, settings.Company, settings.Contact, cancellationToken);
        if (cards.Count == 0)
        {
            return JobErrors.NotFound;
        }

        var card = cards[0];
        return new PdfFile($"job-{card.OrderNo}-{JsonNamingPolicy.KebabCaseLower.ConvertName(card.Kind.ToString())}.pdf", renderer.RenderJobCard(card));
    }
}
