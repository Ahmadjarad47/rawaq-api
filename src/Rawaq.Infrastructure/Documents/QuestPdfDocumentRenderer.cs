using QuestPDF.Fluent;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>QuestPDF behind <see cref="IDocumentRenderer"/>: lays out the invoice, the receipt and the account statement from plain values; nothing is stored.</summary>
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

    public byte[] RenderStickerSheet(StickerSheetDocument document)
    {
        PdfFonts.EnsureReady();
        return new StickerSheetPdfDocument(document, document.CutLines).GeneratePdf();
    }

    public byte[] RenderJobCard(JobCardDocument document)
    {
        PdfFonts.EnsureReady();
        return new JobCardPdfDocument(document).GeneratePdf();
    }

    public byte[] RenderDaySheet(DaySheetDocument document)
    {
        PdfFonts.EnsureReady();
        return new DaySheetPdfDocument(document).GeneratePdf();
    }

    public byte[] RenderStatement(StatementDocument document)
    {
        PdfFonts.EnsureReady();
        return new StatementPdfDocument(document).GeneratePdf();
    }
}
