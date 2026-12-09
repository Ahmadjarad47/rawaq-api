namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Lays out the PDF documents (spec 13 section 6). Implemented in Infrastructure (QuestPDF); pure over its input, nothing is stored.</summary>
public interface IDocumentRenderer
{
    byte[] RenderInvoice(InvoiceDocument document);

    byte[] RenderReceipt(ReceiptDocument document);
}
