using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetReceiptPdf;

internal sealed class GetReceiptPdfQueryHandler(IApplicationDbContext db, IClock clock, IDocumentRenderer renderer) : IQueryHandler<GetReceiptPdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetReceiptPdfQuery query, CancellationToken cancellationToken)
    {
        if (DocumentLanguages.Parse(query.Lang) is not { IsSuccess: true } language)
        {
            return ExportErrors.InvalidLang;
        }

        var loaded = await InvoiceDocumentLoader.ReceiptAsync(db, query.OrderId, query.PaymentId, language.Value, clock.Today, cancellationToken);
        return loaded.IsFailure ? loaded.Error : new PdfFile($"{loaded.Value.ReceiptNo}.pdf", renderer.RenderReceipt(loaded.Value));
    }
}
