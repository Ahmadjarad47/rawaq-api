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

    /// <summary>Spec 16 section 6.1: the QR job card of a delivery or installation job, A4 portrait, no prices.</summary>
    byte[] RenderJobCard(JobCardDocument document);

    /// <summary>Spec 16 section 6.2: the day sheet of a team: the route summary page, then a job card per job.</summary>
    byte[] RenderDaySheet(DaySheetDocument document);
}
