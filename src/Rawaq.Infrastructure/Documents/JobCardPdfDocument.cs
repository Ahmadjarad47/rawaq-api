using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>The QR job card of one job (spec 16 section 6.1): one <see cref="JobCardPage"/> section, A4 portrait.</summary>
public sealed class JobCardPdfDocument(JobCardDocument card) : IDocument
{
    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{JobCardText.For(card.Language).Title(card.Kind)} {card.OrderNo}",
        Author = card.Company.NameEn,
        Creator = "Rawaq",
        Subject = card.OrderNo,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
        new JobCardPage(card).Compose(container);
    }
}
