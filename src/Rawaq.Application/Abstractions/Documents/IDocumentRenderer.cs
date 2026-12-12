namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Lays out the PDF documents (spec 13 section 6). Implemented in Infrastructure (QuestPDF); pure over its input, nothing is stored.</summary>
public interface IDocumentRenderer
{
    byte[] RenderInvoice(InvoiceDocument document);

    byte[] RenderReceipt(ReceiptDocument document);

    /// <summary>The site survey sheet (spec 21 section 6): A4 portrait, no prices.</summary>
    byte[] RenderSurveySheet(SurveySheetDocument document);
    /// <summary>Spec 20 section 6.1: the account statement of a contractor, A4 portrait.</summary>
    byte[] RenderStatement(StatementDocument document);

    /// <summary>Spec 19 section 6: the door sticker sheet, bilingual, with a QR code per door.</summary>
    byte[] RenderStickerSheet(StickerSheetDocument document);
}
