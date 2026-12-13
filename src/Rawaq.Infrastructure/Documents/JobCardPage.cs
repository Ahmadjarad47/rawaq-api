using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// One QR job card as a page section (spec 16 section 6.1, the house style of part 13): the header with the logo, the title and the order badge, and the QR code in the end corner (charcoal on white,
/// carrying only the technician app link); the customer and job cards; the doors table (its header repeats on a second page); the notes; the checklist with empty boxes; the two signature boxes; the footer
/// with the contacts and the page number. The job card document has one such page, the day sheet one per job.
/// </summary>
internal sealed class JobCardPage(JobCardDocument card)
{
    public const float PageMargin = 34;
    private const float QrSize = 86;

    private readonly JobCardText _t = JobCardText.For(card.Language);

    private bool Arabic => card.Language == DocumentLanguage.Ar;

    public void Compose(IDocumentContainer container) =>
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(PageMargin);
            page.DefaultTextStyle(x => x.FontFamily(DocumentTheme.BodyFont).FontSize(9.5f).FontColor(DocumentTheme.Ink));
            if (Arabic)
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
                column.Item().PaddingTop(14).Element(Cards);
                column.Item().PaddingTop(14).Element(DoorsTable);
                if (!string.IsNullOrWhiteSpace(card.JobNotes) || !string.IsNullOrWhiteSpace(card.OrderNotes))
                {
                    column.Item().PaddingTop(10).Element(NotesBlock);
                }

                column.Item().PaddingTop(12).ShowEntire().Column(end =>
                {
                    end.Item().Element(ChecklistBlock);
                    end.Item().PaddingTop(12).Element(Signatures);
                });
            });
            page.Footer().Element(c => JobCardPage.Footer(c, _t, card.Contact));
        });

    private void Header(IContainer container) =>
        container.BorderBottom(2.25f).BorderColor(DocumentTheme.Ink).PaddingBottom(14).Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Row(brand =>
                {
                    brand.ConstantItem(20).Height(44).Svg(PdfFonts.Logo()).FitArea();
                    brand.RelativeItem().PaddingHorizontal(10).AlignMiddle().Column(info =>
                    {
                        info.Item().Text(_t.CompanyName(card.Company)).FontFamily(DocumentTheme.HeadingFont).FontSize(13).Bold();
                        if (_t.CompanyAddress(card.Company) is { Length: > 0 } address)
                        {
                            info.Item().PaddingTop(1).Text(address).FontSize(8).FontColor(DocumentTheme.Muted);
                        }
                    });
                });
                left.Item().PaddingTop(12).Text(_t.Title(card.Kind)).FontFamily(DocumentTheme.HeadingFont).FontSize(22).Bold();
                left.Item().PaddingTop(6).Row(meta =>
                {
                    meta.AutoItem().Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line).PaddingVertical(2.5f).PaddingHorizontal(9)
                        .Text($"{_t.Order} {card.OrderNo}").Bold().FontSize(10.5f);
                    meta.ConstantItem(8);
                    meta.AutoItem().Background(DocumentTheme.Ink).PaddingVertical(2.5f).PaddingHorizontal(9)
                        .Text($"{DocumentText.DateText(card.Date)} · {_t.WindowName(card.Window)}").Bold().FontSize(10.5f).FontColor(DocumentTheme.Linen);
                    meta.RelativeItem();
                });
            });
            row.ConstantItem(16);
            row.ConstantItem(QrSize + 22).Column(qr =>
            {
                qr.Item().Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(6).Padding(5).Width(QrSize + 12).Height(QrSize + 12).Svg(StickerQr.Svg(card.QrUrl)).FitArea();
                qr.Item().PaddingTop(4).Txt(_t.ScanHint, TextSide.Center).FontSize(7).FontColor(DocumentTheme.Muted).LineHeight(1.3f);
            });
        });

    private void Cards(IContainer container) =>
        container.Row(row =>
        {
            row.RelativeItem().Element(c => Card(c, _t.Customer, body =>
            {
                body.Item().PaddingBottom(4).Text(card.CustomerName).FontFamily(DocumentTheme.HeadingFont).FontSize(11.5f).Bold();
                CardRow(body, _t.Phone, card.CustomerPhone is { } phone ? DocumentText.Ltr(phone) : _t.NotSet);
                CardRow(body, _t.Address, card.Address);
            }));
            row.ConstantItem(14);
            row.RelativeItem().Element(c => Card(c, _t.Job, body =>
            {
                CardRow(body, _t.Kind, _t.KindName(card.Kind));
                CardRow(body, _t.Team, card.TeamName);
                if (card.Members.Count > 0)
                {
                    CardRow(body, _t.Members, string.Join(Arabic ? "، " : ", ", card.Members));
                }

                body.Item().PaddingVertical(1.5f).Row(r =>
                {
                    r.RelativeItem().Text(_t.Status).FontColor(DocumentTheme.Ink2);
                    r.AutoItem().Background(StatusSoft(card.Status)).PaddingVertical(1.5f).PaddingHorizontal(8)
                        .Text(_t.StatusName(card.Status)).FontSize(8.5f).Bold().FontColor(StatusColor(card.Status));
                });
            }));
        });

    private static Color StatusColor(JobStatus status) => status switch
    {
        JobStatus.Done => DocumentTheme.Ok,
        JobStatus.OnTheWay => DocumentTheme.Info,
        JobStatus.Failed => DocumentTheme.Bad,
        _ => DocumentTheme.Ink2,
    };

    private static Color StatusSoft(JobStatus status) => status switch
    {
        JobStatus.Done => DocumentTheme.OkSoft,
        JobStatus.OnTheWay => DocumentTheme.InfoSoft,
        JobStatus.Failed => DocumentTheme.BadSoft,
        _ => DocumentTheme.Soft,
    };

    internal static void Card(IContainer container, string title, Action<ColumnDescriptor> body) =>
        container.Background(DocumentTheme.Card).Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).Padding(11).Column(column =>
        {
            column.Item().PaddingBottom(6).Text(title).FontSize(8).Bold().FontColor(DocumentTheme.Muted).LetterSpacing(0.04f);
            body(column);
        });

    private static void CardRow(ColumnDescriptor card, string label, string value) =>
        card.Item().PaddingVertical(1.5f).Row(r =>
        {
            r.RelativeItem().Text(label).FontColor(DocumentTheme.Ink2);
            r.RelativeItem(2.4f).Txt(value, TextSide.End).Bold();
        });

    private void DoorsTable(IContainer container) =>
        container.Column(column =>
        {
            column.Item().PaddingBottom(6).Text(_t.Doors).FontSize(8).Bold().FontColor(DocumentTheme.Muted).LetterSpacing(0.04f);
            if (card.Doors.Count == 0)
            {
                column.Item().Background(DocumentTheme.Linen).Padding(10).Text(_t.NoDoors).FontColor(DocumentTheme.Muted);
                return;
            }

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(22);
                    c.RelativeColumn(1.6f);
                    c.RelativeColumn(0.9f);
                    c.ConstantColumn(70);
                    c.ConstantColumn(40);
                    c.RelativeColumn(1.5f);
                });

                table.Header(header =>
                {
                    HeaderCell(header.Cell(), "#", TextSide.Center);
                    HeaderCell(header.Cell(), _t.Model, TextSide.Start);
                    HeaderCell(header.Cell(), _t.Color, TextSide.Start);
                    HeaderCell(header.Cell(), _t.Size, TextSide.Center);
                    HeaderCell(header.Cell(), _t.Qty, TextSide.Center);
                    HeaderCell(header.Cell(), _t.Units, TextSide.Start);
                });

                for (var i = 0; i < card.Doors.Count; i++)
                {
                    var d = card.Doors[i];
                    var zebra = i % 2 == 1;
                    BodyCell(table.Cell(), zebra).Txt(Number(d.LineNo), TextSide.Center).FontColor(DocumentTheme.Muted).Bold();
                    BodyCell(table.Cell(), zebra).Text(d.Product).Bold();
                    BodyCell(table.Cell(), zebra).Text(d.Color ?? _t.NotSet).FontSize(9);
                    BodyCell(table.Cell(), zebra).Txt(d.Size is { } size ? DocumentText.Ltr(size) : _t.NotSet, TextSide.Center).EnableFontFeature("tnum");
                    BodyCell(table.Cell(), zebra).Txt(Number(d.Qty), TextSide.Center).Bold().FontSize(10.5f);
                    BodyCell(table.Cell(), zebra).Text(codes =>
                    {
                        // The codes flow on as few lines as fit, each kept left to right on its own.
                        codes.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(DocumentTheme.Ink2));
                        if (d.UnitCodes.Count == 0)
                        {
                            codes.Span(_t.NotSet).FontColor(DocumentTheme.Muted);
                        }

                        for (var u = 0; u < d.UnitCodes.Count; u++)
                        {
                            codes.Span((u > 0 ? "  " : string.Empty) + DocumentText.Ltr(d.UnitCodes[u]));
                        }
                    });
                }

                table.Cell().ColumnSpan(4).Background(DocumentTheme.HeaderTint).PaddingVertical(6).PaddingHorizontal(6).Txt(_t.Total, TextSide.End).Bold();
                table.Cell().Background(DocumentTheme.HeaderTint).PaddingVertical(6).Txt(Number(card.Doors.Sum(d => d.Qty)), TextSide.Center).Bold().FontSize(11);
                table.Cell().Background(DocumentTheme.HeaderTint);
            });
        });

    internal static void HeaderCell(IContainer cell, string text, TextSide side) =>
        cell.Background(DocumentTheme.Ink).PaddingVertical(7).PaddingHorizontal(6).Txt(text, side).FontSize(8).Bold().FontColor(DocumentTheme.Linen);

    internal static IContainer BodyCell(IContainer cell, bool zebra) =>
        cell.Background(zebra ? DocumentTheme.Zebra : Colors.White).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(6).PaddingHorizontal(6);

    private void NotesBlock(IContainer container) =>
        container.Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).PaddingVertical(8).PaddingHorizontal(11).Column(column =>
        {
            if (!string.IsNullOrWhiteSpace(card.JobNotes))
            {
                column.Item().Text(_t.Notes).FontSize(8).Bold().FontColor(DocumentTheme.Muted);
                column.Item().PaddingTop(2).Text(card.JobNotes).LineHeight(1.5f);
            }

            if (!string.IsNullOrWhiteSpace(card.OrderNotes))
            {
                column.Item().PaddingTop(string.IsNullOrWhiteSpace(card.JobNotes) ? 0 : 6).Text(_t.OrderNotes).FontSize(8).Bold().FontColor(DocumentTheme.Muted);
                column.Item().PaddingTop(2).Text(card.OrderNotes).LineHeight(1.5f);
            }
        });

    private void ChecklistBlock(IContainer container) =>
        container.Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).Padding(11).Column(column =>
        {
            column.Item().PaddingBottom(7).Text(_t.Checklist).FontSize(8).Bold().FontColor(DocumentTheme.Muted).LetterSpacing(0.04f);
            var checks = _t.Checks(card.Kind);
            var half = (checks.Count + 1) / 2;
            column.Item().Row(row =>
            {
                row.RelativeItem().Column(c => Checks(c, checks.Take(half)));
                row.ConstantItem(16);
                row.RelativeItem().Column(c => Checks(c, checks.Skip(half)));
            });
        });

    private static void Checks(ColumnDescriptor column, IEnumerable<string> items)
    {
        foreach (var item in items)
        {
            column.Item().PaddingVertical(2).Row(r =>
            {
                r.ConstantItem(11).Height(11).Border(1).BorderColor(DocumentTheme.Ink2).CornerRadius(2);
                r.ConstantItem(7);
                r.RelativeItem().AlignMiddle().Text(item).FontSize(9);
            });
        }
    }

    private void Signatures(IContainer container) =>
        container.Column(column =>
        {
            column.Item().PaddingBottom(8).Txt(_t.Acknowledgement(card.Kind), TextSide.Center).FontSize(8.5f).FontColor(DocumentTheme.Ink2);
            column.Item().Row(row =>
            {
                row.RelativeItem().Element(c => SignatureBox(c, _t.CustomerSignature));
                row.ConstantItem(16);
                row.RelativeItem().Element(c => SignatureBox(c, _t.TechnicianSignature));
            });
        });

    private void SignatureBox(IContainer container, string title) =>
        container.Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).Padding(10).Column(box =>
        {
            box.Item().Text(title).FontSize(8).Bold().FontColor(DocumentTheme.Muted);
            box.Item().Height(34);
            box.Item().BorderTop(0.75f).BorderColor(DocumentTheme.Ink2).PaddingTop(4).Row(r =>
            {
                r.RelativeItem().Text(_t.SignName).FontSize(7.5f).FontColor(DocumentTheme.Muted);
                r.RelativeItem().Txt(_t.SignTime, TextSide.End).FontSize(7.5f).FontColor(DocumentTheme.Muted);
            });
        });

    internal static void Footer(IContainer container, JobCardText t, Rawaq.Domain.MasterData.ContactInfo contact) =>
        container.BorderTop(0.75f).BorderColor(DocumentTheme.Line).PaddingTop(8).Row(row =>
        {
            // Each number is its own text item: mixing a spaced phone number with Arabic words in one span lets the bidi algorithm reverse its groups.
            row.AutoItem().Text(DocumentText.Ltr(contact.Phone)).FontSize(8).FontColor(DocumentTheme.Muted);
            if (!string.IsNullOrWhiteSpace(contact.Whatsapp))
            {
                row.AutoItem().PaddingHorizontal(4).Text("·").FontSize(8).FontColor(DocumentTheme.Muted);
                row.AutoItem().PaddingHorizontal(2).Text(t.Whatsapp).FontSize(8).FontColor(DocumentTheme.Muted);
                row.AutoItem().Text(DocumentText.Ltr("+" + contact.Whatsapp)).FontSize(8).FontColor(DocumentTheme.Muted);
            }

            row.AutoItem().PaddingHorizontal(4).Text("·").FontSize(8).FontColor(DocumentTheme.Muted);
            row.AutoItem().Text(DocumentText.Ltr(contact.Email)).FontSize(8).FontColor(DocumentTheme.Muted);
            row.RelativeItem().Text(text =>
            {
                text.AlignEnd();
                text.DefaultTextStyle(x => x.FontSize(8).FontColor(DocumentTheme.Muted));
                text.Span($"{t.Page} ");
                text.CurrentPageNumber();
                text.Span($" {t.Of} ");
                text.TotalPages();
            });
        });

    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
