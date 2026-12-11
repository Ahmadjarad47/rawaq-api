using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The site survey sheet, A4 portrait (spec 21 section 6, the house style of the invoice): the header with the logo, the company and the number; the customer and visit cards; the openings table (its header
/// repeats on every page, an opening outside the size limits gets an orange frame and a mark, the direction is a small plan icon and a word); the summary with the doors by product; the two signature lines and
/// the "final after the customer signs" line; the footer with the contacts and the page number. There are no prices. A draft carries a gray slanted mark and a converted survey the badge of its quote.
/// </summary>
public sealed class SurveySheetPdfDocument(SurveySheetDocument sheet) : IDocument
{
    private const float PageMargin = 34;
    private static readonly Color WatermarkColor = Color.FromARGB(26, 28, 28, 26);
    private static readonly Color Warn = Color.FromHex("#D9822B");
    private static readonly Color WarnSoft = Color.FromHex("#FDF1E3");

    private readonly SurveySheetText _t = SurveySheetText.For(sheet.Language);

    private bool Arabic => sheet.Language == DocumentLanguage.Ar;

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{_t.Title} {sheet.No}",
        Author = _t.CompanyName(sheet.Company),
        Creator = "Rawaq",
        Subject = sheet.ContactName,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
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
                column.Item().PaddingTop(16).Element(Cards);
                if (!string.IsNullOrWhiteSpace(sheet.Notes))
                {
                    column.Item().PaddingTop(10).Element(NotesBlock);
                }

                column.Item().PaddingTop(14).Element(OpeningsTable);
                column.Item().PaddingTop(16).ShowEntire().Column(end =>
                {
                    end.Item().Element(Summary);
                    end.Item().PaddingTop(24).Element(Signatures);
                });
            });
            page.Footer().Element(Footer);

            if (sheet.Status == SurveyStatus.Draft)
            {
                page.Foreground().AlignCenter().AlignMiddle().OffsetX(Arabic ? -20 : -70).OffsetY(Arabic ? 150 : 130).Rotate(-32)
                    .Text(_t.DraftMark).FontFamily(DocumentTheme.HeadingFont).FontSize(Arabic ? 96 : 92).Bold().FontColor(WatermarkColor);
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
                    info.Item().Text(_t.CompanyName(sheet.Company)).FontFamily(DocumentTheme.HeadingFont).FontSize(14.5f).Bold();
                    if (_t.CompanyAddress(sheet.Company) is { Length: > 0 } address)
                    {
                        info.Item().PaddingTop(2).Text(address).FontSize(8.5f).FontColor(DocumentTheme.Muted).LineHeight(1.5f);
                    }

                    if (sheet.Company.CrNo is { Length: > 0 } cr)
                    {
                        info.Item().Text($"{_t.CommercialRegister}: {cr}").FontSize(8.5f).FontColor(DocumentTheme.Muted);
                    }
                });
            });

            row.RelativeItem().Column(title =>
            {
                title.Item().Txt(_t.Title, TextSide.End).FontFamily(DocumentTheme.HeadingFont).FontSize(25).Bold();
                title.Item().PaddingTop(5).ToEnd(c => c.Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line)
                    .PaddingVertical(2.5f).PaddingHorizontal(9).Text(sheet.No).Bold().FontSize(10.5f));
                title.Item().PaddingTop(7).ToEnd(c => c.Table(meta =>
                {
                    meta.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(78);
                        cols.ConstantColumn(88);
                    });
                    MetaRow(meta, _t.VisitDate, DocumentText.DateText(sheet.VisitDate));
                }));
                if (sheet.Status == SurveyStatus.Converted && sheet.QuoteNos.Count > 0)
                {
                    title.Item().PaddingTop(5).ToEnd(c => c.Background(DocumentTheme.OkSoft).Border(0.75f).BorderColor(DocumentTheme.Ok)
                        .PaddingVertical(2.5f).PaddingHorizontal(9)
                        .Text($"{_t.ConvertedTo} {string.Join(Arabic ? "، " : ", ", sheet.QuoteNos)}").FontSize(9).Bold().FontColor(DocumentTheme.Ok));
                }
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
            row.RelativeItem().Element(c => Card(c, _t.Customer, card =>
            {
                card.Item().PaddingBottom(4).Text(sheet.ContactName).FontFamily(DocumentTheme.HeadingFont).FontSize(11.5f).Bold();
                CardRow(card, _t.Phone, DocumentText.Ltr(sheet.Phone));
                CardRow(card, _t.Address, sheet.Address);
                if (!string.IsNullOrWhiteSpace(sheet.City))
                {
                    CardRow(card, _t.City, sheet.City);
                }
            }));
            row.ConstantItem(14);
            row.RelativeItem().Element(c => Card(c, _t.Visit, card =>
            {
                CardRow(card, _t.Team, sheet.TeamName ?? _t.NotSet);
                CardRow(card, _t.Surveyor, sheet.Surveyor ?? _t.NotSet);
                card.Item().PaddingVertical(1.5f).Row(r =>
                {
                    r.RelativeItem().Text(_t.Status).FontColor(DocumentTheme.Ink2);
                    r.AutoItem().Background(StatusSoft(sheet.Status)).PaddingVertical(1.5f).PaddingHorizontal(8)
                        .Text(_t.StatusName(sheet.Status)).FontSize(8.5f).Bold().FontColor(StatusColor(sheet.Status));
                });
                CardRow(card, _t.Openings, Number(sheet.Openings.Count));
                CardRow(card, _t.Doors, Number(sheet.DoorCount));
            }));
        });

    private static Color StatusColor(SurveyStatus status) => status switch
    {
        SurveyStatus.Converted => DocumentTheme.Ok,
        SurveyStatus.Submitted => DocumentTheme.Info,
        _ => DocumentTheme.Muted,
    };

    private static Color StatusSoft(SurveyStatus status) => status switch
    {
        SurveyStatus.Converted => DocumentTheme.OkSoft,
        SurveyStatus.Submitted => DocumentTheme.InfoSoft,
        _ => DocumentTheme.Soft,
    };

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

    private void NotesBlock(IContainer container) =>
        container.Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).PaddingVertical(8).PaddingHorizontal(11).Column(column =>
        {
            column.Item().Text(_t.Notes).FontSize(8).Bold().FontColor(DocumentTheme.Muted);
            column.Item().PaddingTop(2).Text(sheet.Notes!).LineHeight(1.5f);
        });

    private void OpeningsTable(IContainer container) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(22);
                c.RelativeColumn(1.1f);
                c.ConstantColumn(70);
                c.ConstantColumn(36);
                c.ConstantColumn(86);
                c.RelativeColumn(1.2f);
                c.ConstantColumn(54);
                c.ConstantColumn(36);
                c.RelativeColumn(1.1f);
            });

            table.Header(header =>
            {
                HeaderCell(header.Cell(), "#", TextSide.Center);
                HeaderCell(header.Cell(), _t.Room, TextSide.Start);
                HeaderCell(header.Cell(), _t.Size, TextSide.Center);
                HeaderCell(header.Cell(), _t.Wall, TextSide.Center);
                HeaderCell(header.Cell(), _t.Direction, TextSide.Start);
                HeaderCell(header.Cell(), _t.Product, TextSide.Start);
                HeaderCell(header.Cell(), _t.Color, TextSide.Start);
                HeaderCell(header.Cell(), _t.Qty, TextSide.Center);
                HeaderCell(header.Cell(), _t.Notes, TextSide.Start);
            });

            for (var i = 0; i < sheet.Openings.Count; i++)
            {
                var o = sheet.Openings[i];
                var zebra = i % 2 == 1;
                BodyCell(table.Cell(), zebra, o.OutOfRange, first: true).Txt(Number(o.No), TextSide.Center).FontColor(DocumentTheme.Muted).Bold();
                BodyCell(table.Cell(), zebra, o.OutOfRange).Text(o.Room).Bold();
                BodyCell(table.Cell(), zebra, o.OutOfRange).Column(size =>
                {
                    size.Item().Txt(DocumentText.Ltr($"{Number(o.Width)} × {Number(o.Height)}"), TextSide.Center).Bold().FontSize(10).EnableFontFeature("tnum");
                    if (o.OutOfRange)
                    {
                        size.Item().PaddingTop(2).AlignCenter().Background(Warn).PaddingVertical(0.8f).PaddingHorizontal(5)
                            .Text(_t.OutOfRange).FontSize(7).Bold().FontColor(Colors.White);
                    }
                });
                BodyCell(table.Cell(), zebra, o.OutOfRange).Txt(o.WallDepth is { } wall ? Number(wall) : "—", TextSide.Center).EnableFontFeature("tnum");
                BodyCell(table.Cell(), zebra, o.OutOfRange).Row(direction =>
                {
                    direction.ConstantItem(17).Height(17).AlignMiddle().Svg(SurveyDirectionIcons.For(o.Direction));
                    direction.ConstantItem(5);
                    direction.RelativeItem().AlignMiddle().Text(_t.DirectionName(o.Direction)).FontSize(8.5f);
                });
                BodyCell(table.Cell(), zebra, o.OutOfRange).Text(o.Product ?? _t.NotSet).FontSize(9);
                BodyCell(table.Cell(), zebra, o.OutOfRange).Text(o.Color ?? _t.NotSet).FontSize(9);
                BodyCell(table.Cell(), zebra, o.OutOfRange).Txt(Number(o.Qty), TextSide.Center).Bold();
                BodyCell(table.Cell(), zebra, o.OutOfRange, last: true).Text(o.Notes ?? string.Empty).FontSize(8.5f).FontColor(DocumentTheme.Ink2);
            }
        });

    private static void HeaderCell(IContainer cell, string text, TextSide side) =>
        cell.Background(DocumentTheme.Ink).PaddingVertical(7).PaddingHorizontal(6).Txt(text, side).FontSize(8).Bold().FontColor(DocumentTheme.Linen);

    /// <summary>A body cell. An opening outside the size limits gets a warm tint and an orange frame: top and bottom on every cell, the outer side on the first and the last.</summary>
    private IContainer BodyCell(IContainer cell, bool zebra, bool warn, bool first = false, bool last = false)
    {
        var box = cell.Background(warn ? WarnSoft : zebra ? DocumentTheme.Zebra : Colors.White);
        if (!warn)
        {
            return box.BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(6).PaddingHorizontal(6);
        }

        box = box.BorderTop(1.1f).BorderBottom(1.1f).BorderColor(Warn);
        if (first)
        {
            box = Arabic ? box.BorderRight(1.1f).BorderColor(Warn) : box.BorderLeft(1.1f).BorderColor(Warn);
        }

        if (last)
        {
            box = Arabic ? box.BorderLeft(1.1f).BorderColor(Warn) : box.BorderRight(1.1f).BorderColor(Warn);
        }

        return box.PaddingVertical(6).PaddingHorizontal(6);
    }

    private void Summary(IContainer container) =>
        container.Row(row =>
        {
            row.RelativeItem(1.3f).Element(c => Card(c, _t.ByProduct, card =>
            {
                foreach (var total in sheet.Totals)
                {
                    card.Item().PaddingVertical(2).Row(r =>
                    {
                        r.RelativeItem().Text(total.Product ?? _t.NoProduct).FontColor(total.Product is null ? DocumentTheme.Muted : DocumentTheme.Ink);
                        r.AutoItem().Text(Number(total.Qty)).Bold();
                    });
                }
            }));
            row.ConstantItem(18);
            row.RelativeItem(1f).Background(DocumentTheme.Ink).CornerRadius(10).Padding(16).Column(box =>
            {
                box.Item().PaddingBottom(6).Text(_t.Summary).FontSize(8).Bold().FontColor(DocumentTheme.TotalsMuted);
                SummaryRow(box, _t.Openings, Number(sheet.Openings.Count));
                box.Item().PaddingTop(6).BorderTop(0.75f).BorderColor(DocumentTheme.TotalsLine).PaddingTop(8).Row(doors =>
                {
                    doors.RelativeItem().AlignMiddle().Text(_t.Doors).FontSize(10.5f).FontColor(DocumentTheme.TotalsMuted);
                    doors.AutoItem().AlignMiddle().Text(Number(sheet.DoorCount)).FontFamily(DocumentTheme.HeadingFont).FontSize(18).Bold().FontColor(Colors.White);
                });
            });
        });

    private static void SummaryRow(ColumnDescriptor column, string label, string value) =>
        column.Item().PaddingVertical(3).Row(r =>
        {
            r.RelativeItem().Text(label).FontSize(10.5f).FontColor(DocumentTheme.TotalsMuted);
            r.AutoItem().Text(value).FontSize(10.5f).Bold().FontColor(DocumentTheme.Linen);
        });

    private void Signatures(IContainer container) =>
        container.Column(column =>
        {
            column.Item().PaddingBottom(34).Txt(_t.FinalNote, TextSide.Center).FontSize(9).Bold().FontColor(DocumentTheme.Ink2);
            column.Item().Row(row =>
            {
                Line(row.ConstantItem(170), _t.CustomerSignature);
                row.RelativeItem();
                Line(row.ConstantItem(170), _t.SurveyorSignature);
            });
        });

    private static void Line(IContainer container, string label) =>
        container.BorderTop(0.75f).BorderColor(DocumentTheme.Ink2).PaddingTop(4).Txt(label, TextSide.Center).FontSize(8.5f).FontColor(DocumentTheme.Muted);

    private void Footer(IContainer container) =>
        container.BorderTop(0.75f).BorderColor(DocumentTheme.Line).PaddingTop(8).Row(row =>
        {
            row.RelativeItem(1.6f).Column(notes =>
            {
                if (_t.CompanyNote(sheet.Company) is { Length: > 0 } note)
                {
                    notes.Item().Text(note).FontSize(8).FontColor(DocumentTheme.Muted).LineHeight(1.6f);
                }
            });
            row.ConstantItem(16);
            row.RelativeItem(1f).Column(contacts =>
            {
                // Each number is its own text item: mixing a spaced phone number with Arabic words in one span lets the bidi algorithm reverse its groups.
                contacts.Item().Row(r =>
                {
                    r.RelativeItem();
                    r.AutoItem().Text(DocumentText.Ltr(sheet.Contact.Phone)).FontSize(8).FontColor(DocumentTheme.Muted);
                    if (!string.IsNullOrWhiteSpace(sheet.Contact.Whatsapp))
                    {
                        r.AutoItem().PaddingHorizontal(4).Text("·").FontSize(8).FontColor(DocumentTheme.Muted);
                        r.AutoItem().PaddingHorizontal(2).Text(_t.Whatsapp).FontSize(8).FontColor(DocumentTheme.Muted);
                        r.AutoItem().Text(DocumentText.Ltr("+" + sheet.Contact.Whatsapp)).FontSize(8).FontColor(DocumentTheme.Muted);
                    }
                });
                contacts.Item().Txt(DocumentText.Ltr(sheet.Contact.Email), TextSide.End).FontSize(8).FontColor(DocumentTheme.Muted);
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

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
