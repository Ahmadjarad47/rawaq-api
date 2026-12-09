using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The invoice, A4 portrait (spec 13 section 6.1, preview 13-documents-preview.html): the header with the logo, the company and the number; the two cards; the item table
/// (its header repeats on every page); the totals box and the payments; the footer with the terms line, the contacts and the page number. A proforma carries a gray
/// diagonal mark, an invoice of a cancelled order a red stamp.
/// </summary>
public sealed class InvoicePdfDocument(InvoiceDocument invoice) : IDocument
{
    private const float PageMargin = 34;
    private static readonly Color WatermarkColor = Color.FromARGB(22, 28, 28, 26);

    private readonly DocumentText _t = DocumentText.For(invoice.Language);

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{(invoice.InvoiceNo is null ? _t.Proforma : _t.Invoice)} {invoice.InvoiceNo ?? invoice.OrderNo}",
        Author = _t.CompanyName(invoice.Company),
        Creator = "Rawaq",
        Subject = invoice.OrderNo,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(PageMargin);
            page.DefaultTextStyle(x => x.FontFamily(DocumentTheme.BodyFont).FontSize(9.5f).FontColor(DocumentTheme.Ink));
            if (invoice.Language == DocumentLanguage.Ar)
            {
                page.ContentFromRightToLeft();
            }
            else
            {
                page.ContentFromLeftToRight();
            }

            page.Content().Column(column =>
            {
                column.Item().Element(Header);
                column.Item().PaddingTop(18).Element(Cards);
                column.Item().PaddingTop(4).Element(Items);
                column.Item().PaddingTop(16).ShowEntire().Element(Bottom);
            });
            page.Footer().Element(Footer);

            if (invoice.Kind == InvoiceKind.Proforma)
            {
                // Horizontal, in the lower part of the page: a rotated mark pivots on its corner, drifts off-centre
                // and disappears behind the dark totals box.
                page.Foreground().AlignCenter().AlignMiddle().OffsetY(210).Text(_t.ProformaMark)
                    .FontFamily(DocumentTheme.HeadingFont).FontSize(_t.Arabic ? 96 : 76).Bold().FontColor(WatermarkColor);
            }
            else if (invoice.Kind == InvoiceKind.Cancelled)
            {
                page.Foreground().AlignCenter().AlignTop().OffsetY(260).Rotate(-14).Border(3.2f).BorderColor(DocumentTheme.Bad)
                    .PaddingVertical(4).PaddingHorizontal(22)
                    .Text(_t.CancelledMark).FontFamily(DocumentTheme.HeadingFont).FontSize(34).Bold().FontColor(DocumentTheme.Bad);
            }
        });
    }

    private void Header(IContainer container) =>
        container.BorderBottom(2.25f).BorderColor(DocumentTheme.Ink).PaddingBottom(16).Row(row =>
        {
            row.RelativeItem().Row(brand =>
            {
                brand.ConstantItem(58).Height(50).Image(PdfFonts.Logo()).FitArea();
                brand.RelativeItem().PaddingHorizontal(12).AlignMiddle().Column(info =>
                {
                    info.Item().Text(_t.CompanyName(invoice.Company)).FontFamily(DocumentTheme.HeadingFont).FontSize(14.5f).Bold();
                    if (_t.CompanyAddress(invoice.Company) is { Length: > 0 } address)
                    {
                        info.Item().PaddingTop(2).Text(address).FontSize(8.5f).FontColor(DocumentTheme.Muted).LineHeight(1.5f);
                    }

                    if (invoice.Company.CrNo is { Length: > 0 } cr)
                    {
                        info.Item().Text($"{_t.CommercialRegister}: {cr}").FontSize(8.5f).FontColor(DocumentTheme.Muted);
                    }
                });
            });

            row.RelativeItem().Column(title =>
            {
                title.Item().Txt(invoice.Kind == InvoiceKind.Proforma ? _t.Proforma : _t.Invoice, TextSide.End)
                    .FontFamily(DocumentTheme.HeadingFont).FontSize(invoice.Kind == InvoiceKind.Proforma ? 20 : 25).Bold();
                if (invoice.InvoiceNo is { } number)
                {
                    title.Item().PaddingTop(5).ToEnd(c => c.Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line)
                        .PaddingVertical(2.5f).PaddingHorizontal(9).Text(number).Bold().FontSize(10.5f));
                }

                title.Item().PaddingTop(7).ToEnd(c => c.Table(meta =>
                {
                    meta.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(78);
                        cols.ConstantColumn(88);
                    });
                    MetaRow(meta, _t.IssueDate, DocumentText.DateText(invoice.IssueDate));
                    MetaRow(meta, _t.DueDate, DocumentText.DateText(invoice.DueDate));
                    MetaRow(meta, _t.OrderNo, invoice.OrderNo);
                }));
            });
        });

    private static void MetaRow(TableDescriptor table, string label, string value)
    {
        table.Cell().PaddingVertical(1).Text(label).FontSize(8.5f).FontColor(DocumentTheme.Ink2);
        table.Cell().PaddingVertical(1).Text(value).FontSize(8.5f).Bold();
    }

    private void Cards(IContainer container) =>
        container.Row(row =>
        {
            row.RelativeItem().Element(c => Card(c, _t.BillTo, card =>
            {
                card.Item().PaddingBottom(4).Text(invoice.CustomerName).FontFamily(DocumentTheme.HeadingFont).FontSize(11.5f).Bold();
                if (invoice.CustomerPhone is { Length: > 0 } phone)
                {
                    CardRow(card, _t.Phone, DocumentText.Ltr(phone));
                }

                CardRow(card, _t.Site, invoice.Site);
            }));
            row.ConstantItem(14);
            row.RelativeItem().Element(c => Card(c, _t.OrderDetails, card =>
            {
                card.Item().Row(r =>
                {
                    r.RelativeItem().Text(_t.Stage).FontColor(DocumentTheme.Ink2);
                    r.AutoItem().Background(DocumentTheme.InfoSoft).PaddingVertical(1.5f).PaddingHorizontal(8)
                        .Text(_t.StageName(invoice.Stage)).FontSize(8.5f).Bold().FontColor(DocumentTheme.Info);
                });
                CardRow(card, _t.Doors, invoice.DoorCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
                CardRow(card, _t.OrderDate, DocumentText.DateText(invoice.OrderDate));
            }));
        });

    private static void Card(IContainer container, string title, Action<ColumnDescriptor> body) =>
        container.Background(DocumentTheme.Card).Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).Padding(11).Column(column =>
        {
            column.Item().PaddingBottom(7).Text(title).FontSize(8).Bold().FontColor(DocumentTheme.Muted).LetterSpacing(0.04f);
            body(column);
        });

    private static void CardRow(ColumnDescriptor card, string label, string value) =>
        card.Item().PaddingVertical(1.5f).Row(r =>
        {
            r.RelativeItem().Text(label).FontColor(DocumentTheme.Ink2);
            r.RelativeItem(2).Txt(value, TextSide.End).Bold();
        });

    private void Items(IContainer container) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(28);
                c.RelativeColumn(1);
                c.ConstantColumn(46);
                c.ConstantColumn(78);
                c.ConstantColumn(86);
            });

            table.Header(header =>
            {
                HeaderCell(header.Cell(), "#", center: true);
                HeaderCell(header.Cell(), _t.Product);
                HeaderCell(header.Cell(), _t.Quantity, center: true);
                HeaderCell(header.Cell(), _t.UnitPrice, end: true);
                HeaderCell(header.Cell(), _t.LineTotal, end: true);
            });

            for (var i = 0; i < invoice.Lines.Count; i++)
            {
                var line = invoice.Lines[i];
                var zebra = i % 2 == 1;
                BodyCell(table.Cell(), zebra).Txt(line.No.ToString(System.Globalization.CultureInfo.InvariantCulture), TextSide.Center);
                BodyCell(table.Cell(), zebra).Column(name =>
                {
                    name.Item().Text(line.Name).Bold();
                    var detail = string.Join(" · ", new[] { line.Color, line.Width is { } w && line.Height is { } h ? $"{w} × {h} {_t.Centimeters}" : null }.Where(x => !string.IsNullOrEmpty(x)));
                    if (detail.Length > 0)
                    {
                        name.Item().PaddingTop(1).Text(detail).FontSize(8).FontColor(DocumentTheme.Muted);
                    }
                });
                BodyCell(table.Cell(), zebra).Txt(line.Qty.ToString(System.Globalization.CultureInfo.InvariantCulture), TextSide.Center);
                BodyCell(table.Cell(), zebra).Txt(DocumentText.Money(line.UnitPrice), TextSide.End);
                BodyCell(table.Cell(), zebra).Txt(DocumentText.Money(line.Total), TextSide.End).Bold();
            }
        });

    private static void HeaderCell(IContainer cell, string text, bool center = false, bool end = false)
    {
        var box = cell.Background(DocumentTheme.Ink).PaddingVertical(7).PaddingHorizontal(8);
        box.Txt(text, center ? TextSide.Center : end ? TextSide.End : TextSide.Start).FontSize(8.5f).Bold().FontColor(DocumentTheme.Linen);
    }

    private static IContainer BodyCell(IContainer cell, bool zebra) =>
        cell.Background(zebra ? DocumentTheme.Zebra : Colors.White).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(7).PaddingHorizontal(8);

    private void Bottom(IContainer container) =>
        container.Row(row =>
        {
            row.RelativeItem(1.2f).Element(Payments);
            row.ConstantItem(18);
            row.RelativeItem(1f).Element(Totals);
        });

    private void Payments(IContainer container)
    {
        if (invoice.Payments.Count == 0)
        {
            return;
        }

        container.Column(column =>
        {
            column.Item().PaddingBottom(6).Text(_t.Payments).FontSize(9).Bold().FontColor(DocumentTheme.Muted);
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(58);
                    c.RelativeColumn(1);
                    c.ConstantColumn(92);
                    c.ConstantColumn(58);
                });
                table.Header(h =>
                {
                    PayHeader(h.Cell(), _t.Date);
                    PayHeader(h.Cell(), _t.Method);
                    PayHeader(h.Cell(), _t.ReceiptNo);
                    PayHeader(h.Cell(), _t.Amount, end: true);
                });
                foreach (var p in invoice.Payments)
                {
                    PayCell(table.Cell()).Text(DocumentText.DateText(p.Date));
                    PayCell(table.Cell()).Text(_t.MethodName(p.Method));
                    PayCell(table.Cell()).Text(p.ReceiptNo);
                    PayCell(table.Cell()).Txt(DocumentText.Money(p.Amount), TextSide.End);
                }
            });
        });
    }

    private static void PayHeader(IContainer cell, string text, bool end = false)
    {
        var box = cell.Background(DocumentTheme.HeaderTint).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(5).PaddingHorizontal(6);
        box.Txt(text, end ? TextSide.End : TextSide.Start).FontSize(8.5f).Bold().FontColor(DocumentTheme.Muted);
    }

    private static IContainer PayCell(IContainer cell) =>
        cell.BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(5).PaddingHorizontal(6);

    private void Totals(IContainer container) =>
        container.Background(DocumentTheme.Ink).CornerRadius(10).Padding(16).Column(column =>
        {
            TotalRow(column, _t.Total, _t.MoneyWithCurrency(invoice.Total));
            TotalRow(column, _t.Paid, _t.MoneyWithCurrency(invoice.Paid));
            column.Item().PaddingTop(8).BorderTop(0.75f).BorderColor(DocumentTheme.TotalsLine).PaddingTop(10).Row(due =>
            {
                due.RelativeItem().AlignMiddle().Column(label =>
                {
                    label.Item().Text(_t.Remaining).FontSize(10.5f).FontColor(DocumentTheme.TotalsMuted);
                    if (invoice.Due <= 0 && invoice.Total > 0)
                    {
                        label.Item().PaddingTop(3).ToStart(c => c.Background(DocumentTheme.Ok).PaddingVertical(1.5f).PaddingHorizontal(7)
                            .Text(_t.PaidInFull).FontSize(8).Bold().FontColor(Colors.White));
                    }
                });
                due.AutoItem().AlignMiddle().Text(_t.MoneyWithCurrency(invoice.Due))
                    .FontFamily(DocumentTheme.HeadingFont).FontSize(16).Bold().FontColor(Colors.White);
            });
        });

    private static void TotalRow(ColumnDescriptor column, string label, string value) =>
        column.Item().PaddingVertical(3).Row(r =>
        {
            r.RelativeItem().Text(label).FontSize(10.5f).FontColor(DocumentTheme.TotalsMuted);
            r.AutoItem().Text(value).FontSize(10.5f).Bold().FontColor(DocumentTheme.Linen);
        });

    private void Footer(IContainer container) =>
        container.BorderTop(0.75f).BorderColor(DocumentTheme.Line).PaddingTop(8).Row(row =>
        {
            row.RelativeItem(1.6f).Column(notes =>
            {
                if (_t.CompanyNote(invoice.Company) is { Length: > 0 } note)
                {
                    notes.Item().Text(note).FontSize(8).FontColor(DocumentTheme.Muted).LineHeight(1.6f);
                }

                if (invoice.Kind == InvoiceKind.Proforma)
                {
                    notes.Item().PaddingTop(2).Text(_t.ProformaNote).FontSize(8).FontColor(DocumentTheme.Muted).LineHeight(1.6f);
                }
            });
            row.ConstantItem(16);
            row.RelativeItem(1f).Column(contacts =>
            {
                // Each number is its own text item: mixing a spaced phone number with Arabic words in one span
                // lets the bidi algorithm reverse its groups ("0000 2290 +965").
                contacts.Item().Row(r =>
                {
                    r.RelativeItem();
                    r.AutoItem().Text(DocumentText.Ltr(invoice.Contact.Phone)).FontSize(8).FontColor(DocumentTheme.Muted);
                    if (!string.IsNullOrWhiteSpace(invoice.Contact.Whatsapp))
                    {
                        r.AutoItem().PaddingHorizontal(4).Text("·").FontSize(8).FontColor(DocumentTheme.Muted);
                        r.AutoItem().PaddingHorizontal(2).Text(_t.Whatsapp).FontSize(8).FontColor(DocumentTheme.Muted);
                        r.AutoItem().Text(DocumentText.Ltr("+" + invoice.Contact.Whatsapp)).FontSize(8).FontColor(DocumentTheme.Muted);
                    }
                });
                contacts.Item().Txt(DocumentText.Ltr(invoice.Contact.Email), TextSide.End).FontSize(8).FontColor(DocumentTheme.Muted);
                contacts.Item().Text(text =>
                {
                    text.AlignEnd();
                    text.DefaultTextStyle(x => x.FontSize(8).FontColor(DocumentTheme.Muted));
                    text.Span($"{_t.Page} ");
                    text.CurrentPageNumber();
                    text.Span($" {_t.Of} ");
                    text.TotalPages();
                });
            });
        });
}
