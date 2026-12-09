using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetInvoicePdf;

internal sealed class GetInvoicePdfQueryHandler(IApplicationDbContext db, IClock clock, IDocumentRenderer renderer) : IQueryHandler<GetInvoicePdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetInvoicePdfQuery query, CancellationToken cancellationToken)
    {
        if (DocumentLanguages.Parse(query.Lang) is not { IsSuccess: true } language)
        {
            return ExportErrors.InvalidLang;
        }

        var loaded = await InvoiceDocumentLoader.InvoiceAsync(db, query.OrderId, language.Value, clock.Today, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var document = loaded.Value;
        var name = document.InvoiceNo is { } no ? $"{no}.pdf" : $"proforma-{document.OrderNo}.pdf";
        return new PdfFile(name, renderer.RenderInvoice(document));
    }
}
