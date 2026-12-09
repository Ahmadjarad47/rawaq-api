using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.Common;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The payment receipt, A5 landscape (spec 13 section 6.2, preview 13-documents-preview.html): the short header, the "received from" line, the amount in figures and in
/// words, four small facts (method, order, invoice, balance after the payment) and the signature lines, with the dashed charcoal band on the left edge.
/// </summary>
public sealed class ReceiptPdfDocument(ReceiptDocument receipt) : IDocument
{
    private readonly DocumentText _t = DocumentText.For(receipt.Language);

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{_t.Receipt} {receipt.ReceiptNo}",
        Author = _t.CompanyName(receipt.Company),
        Creator = "Rawaq",
        Subject = receipt.OrderNo,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
        container.Page(page =>
        {
            page.Size(PageSizes.A5.Landscape());
            page.MarginVertical(26);
            page.MarginHorizontal(34);
            page.DefaultTextStyle(x => x.FontFamily(DocumentTheme.BodyFont).FontSize(10).FontColor(DocumentTheme.Ink));
            if (receipt.Language == DocumentLanguage.Ar)
            {
                page.ContentFromRightToLeft();
            }
            else
            {
                page.ContentFromLeftToRight();
            }

            page.Background().AlignLeft().Width(9).Column(band =>
            {
                for (var y = 0; y < 24; y++)
                {
                    band.Item().Height(10).Background(DocumentTheme.Ink);
                    band.Item().Height(8);
                }
            });

            page.Content().Column(column =>
            {
                column.Item().Element(Header);
                column.Item().PaddingTop(16).Element(From);
                column.Item().PaddingTop(10).Element(Amount);
                column.Item().PaddingTop(12).Element(Facts);
                column.Item().Extend().AlignBottom().Element(Signatures);
            });
        });
    }

    private void Header(IContainer container) =>
        container.BorderBottom(1.5f).BorderColor(DocumentTheme.Ink).PaddingBottom(11).Row(row =>
        {
            row.RelativeItem().Row(brand =>
            {
                brand.ConstantItem(46).Height(40).Image(PdfFonts.Logo()).FitArea();
                brand.RelativeItem().PaddingHorizontal(10).AlignMiddle().Column(info =>
                {
                    info.Item().Text(_t.CompanyName(receipt.Company)).FontFamily(DocumentTheme.HeadingFont).FontSize(13).Bold();
                    if (receipt.Company.CrNo is { Length: > 0 } cr)
                    {
                        info.Item().Text($"{_t.CommercialRegister}: {cr}").FontSize(8.5f).FontColor(DocumentTheme.Muted);
                    }
                });
            });
            row.RelativeItem().Column(title =>
            {
                title.Item().Txt(_t.Receipt, TextSide.End).FontFamily(DocumentTheme.HeadingFont).FontSize(20).Bold();
                title.Item().PaddingTop(3).ToEnd(c => c.Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line)
                    .PaddingVertical(2.5f).PaddingHorizontal(9).Text(receipt.ReceiptNo).Bold().FontSize(10.5f));
            });
        });

    private void From(IContainer container) =>
        container.Text(text =>
        {
            text.DefaultTextStyle(x => x.FontSize(12.5f).LineHeight(1.9f));
            text.Span($"{_t.ReceivedFrom} ");
            text.Span($" {receipt.CustomerName} ").Bold().Underline().DecorationDotted().DecorationColor(DocumentTheme.Muted);
            text.Span($"  {_t.On} ");
            text.Span($" {DocumentText.DateText(receipt.Date)} ").Bold().Underline().DecorationDotted().DecorationColor(DocumentTheme.Muted);
        });

    private void Amount(IContainer container) =>
        container.Row(row =>
        {
            row.AutoItem().Background(DocumentTheme.Ink).PaddingVertical(10).PaddingHorizontal(18).AlignMiddle().Text(text =>
            {
                text.Span(DocumentText.Money(receipt.Amount)).FontFamily(DocumentTheme.HeadingFont).FontSize(21).Bold().FontColor(Colors.White);
                text.Span($" {_t.Currency}").FontSize(10).FontColor(DocumentTheme.Linen);
            });
            row.ConstantItem(12);
            row.RelativeItem().Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line).PaddingVertical(8).PaddingHorizontal(12).Column(words =>
            {
                words.Item().Text(_t.AmountInWords).FontSize(8).FontColor(DocumentTheme.Muted);
                words.Item().PaddingTop(2).Text(receipt.Language == DocumentLanguage.Ar ? AmountInWords.Arabic(receipt.Amount) : AmountInWords.English(receipt.Amount))
                    .FontSize(11).Bold().LineHeight(1.6f);
            });
        });

    private void Facts(IContainer container) =>
        container.Row(row =>
        {
            Fact(row, _t.PaymentMethod, _t.MethodName(receipt.Method));
            row.ConstantItem(8);
            Fact(row, _t.ForOrder, receipt.OrderNo);
            row.ConstantItem(8);
            Fact(row, _t.InvoiceNo, receipt.InvoiceNo ?? "—");
            row.ConstantItem(8);
            Fact(row, _t.RemainingAfter, _t.MoneyWithCurrency(receipt.RemainingAfter));
        });

    private static void Fact(RowDescriptor row, string label, string value) =>
        row.RelativeItem().Background(DocumentTheme.Card).Border(0.75f).BorderColor(DocumentTheme.Line).PaddingVertical(6).PaddingHorizontal(9).Column(c =>
        {
            c.Item().Text(label).FontSize(8).FontColor(DocumentTheme.Muted);
            c.Item().PaddingTop(2).Text(value).FontSize(10).Bold();
        });

    private void Signatures(IContainer container) =>
        container.Row(row =>
        {
            Line(row.ConstantItem(150), _t.ReceiverSignature);
            row.RelativeItem();
            Line(row.ConstantItem(150), _t.CompanySeal);
        });

    private static void Line(IContainer container, string label) =>
        container.BorderTop(0.75f).BorderColor(DocumentTheme.Ink2).PaddingTop(4).Txt(label, TextSide.Center).FontSize(8.5f).FontColor(DocumentTheme.Muted);
}
