using QuestPDF.Fluent;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>QuestPDF behind <see cref="IDocumentRenderer"/>: lays out the invoice and the receipt from plain values; nothing is stored.</summary>
internal sealed class QuestPdfDocumentRenderer : IDocumentRenderer
{
    public byte[] RenderInvoice(InvoiceDocument document)
    {
        PdfFonts.EnsureReady();
        return new InvoicePdfDocument(document).GeneratePdf();
    }

    public byte[] RenderSurveySheet(SurveySheetDocument document)
    {
        PdfFonts.EnsureReady();
        return new SurveySheetPdfDocument(document).GeneratePdf();
    }

    public byte[] RenderReceipt(ReceiptDocument document)
    {
        PdfFonts.EnsureReady();
        return new ReceiptPdfDocument(document).GeneratePdf();
    }
}
