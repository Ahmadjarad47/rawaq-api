using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Statements.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Statements.Queries.GetStatementPdf;

internal sealed class GetStatementPdfQueryHandler(IApplicationDbContext db, IClock clock, IDocumentRenderer renderer) : IQueryHandler<GetStatementPdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetStatementPdfQuery query, CancellationToken cancellationToken)
    {
        if (DocumentLanguages.Parse(query.Lang) is not { IsSuccess: true } language)
        {
            return ExportErrors.InvalidLang;
        }

        var loaded = await StatementDocumentLoader.LoadAsync(db, query.Filter, language.Value, clock.Today, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var document = loaded.Value;
        return new PdfFile(StatementDocumentLoader.BaseName(document.Customer.Id, document.Customer.Name, clock.Today) + ".pdf", renderer.RenderStatement(document));
    }
}
