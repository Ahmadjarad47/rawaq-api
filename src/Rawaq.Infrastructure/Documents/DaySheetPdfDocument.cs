using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The day sheet of a team (spec 16 section 6.2): a summary page (the header with the team and the day, the members, the stops against the capacity with an orange warning when over, and the route table:
/// window, type, order or ticket, customer, phone, address, doors and an empty box the technician ticks), then a <see cref="JobCardPage"/> for every job. An empty day is the summary page with a note.
/// </summary>
public sealed class DaySheetPdfDocument(DaySheetDocument sheet) : IDocument
{
    private static readonly Color Warn = Color.FromHex("#D9822B");
    private static readonly Color WarnSoft = Color.FromHex("#FDF1E3");

    private readonly JobCardText _t = JobCardText.For(sheet.Language);

    private bool Arabic => sheet.Language == DocumentLanguage.Ar;

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{_t.DaySheetTitle} {DocumentText.DateText(sheet.Date)}",
        Author = sheet.Company.NameEn,
        Creator = "Rawaq",
        Subject = sheet.TeamName,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(JobCardPage.PageMargin);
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
                column.Item().PaddingTop(14).Element(Summary);
                column.Item().PaddingTop(16).PaddingBottom(6).Text(_t.Route).FontSize(8).Bold().FontColor(DocumentTheme.Muted).LetterSpacing(0.04f);
                if (sheet.Rows.Count == 0)
                {
                    column.Item().Background(DocumentTheme.Linen).Border(0.75f).BorderColor(DocumentTheme.Line).CornerRadius(8).Padding(16)
                        .Txt(_t.Empty, TextSide.Center).FontSize(10.5f).FontColor(DocumentTheme.Muted);
                }
                else
                {
                    column.Item().Element(RouteTable);
                }
            });
            page.Footer().Element(c => JobCardPage.Footer(c, _t, sheet.Contact));
        });

        foreach (var card in sheet.Cards)
        {
            new JobCardPage(card).Compose(container);
        }
    }

    private void Header(IContainer container) =>
        container.BorderBottom(2.25f).BorderColor(DocumentTheme.Ink).PaddingBottom(14).Row(row =>
        {
            row.RelativeItem().Row(brand =>
            {
                brand.ConstantItem(20).Height(44).Svg(PdfFonts.Logo()).FitArea();
                brand.RelativeItem().PaddingHorizontal(10).AlignMiddle().Column(info =>
                {
                    info.Item().Text(_t.CompanyName(sheet.Company)).FontFamily(DocumentTheme.HeadingFont).FontSize(13).Bold();
                    if (_t.CompanyAddress(sheet.Company) is { Length: > 0 } address)
                    {
                        info.Item().PaddingTop(1).Text(address).FontSize(8).FontColor(DocumentTheme.Muted);
                    }
                });
            });
            row.RelativeItem().Column(title =>
            {
                title.Item().Txt(_t.DaySheetTitle, TextSide.End).FontFamily(DocumentTheme.HeadingFont).FontSize(24).Bold();
                title.Item().PaddingTop(5).ToEnd(c => c.Background(DocumentTheme.Ink).PaddingVertical(2.5f).PaddingHorizontal(9)
                    .Text(DocumentText.DateText(sheet.Date)).Bold().FontSize(10.5f).FontColor(DocumentTheme.Linen));
            });
        });

    private void Summary(IContainer container) =>
        container.Row(row =>
        {
            row.RelativeItem(1.5f).Element(c => JobCardPage.Card(c, _t.Team, body =>
            {
                body.Item().PaddingBottom(4).Text(sheet.TeamName).FontFamily(DocumentTheme.HeadingFont).FontSize(11.5f).Bold();
                body.Item().PaddingVertical(1.5f).Row(r =>
                {
                    r.RelativeItem().Text(_t.Kind).FontColor(DocumentTheme.Ink2);
                    r.RelativeItem(2.4f).Txt(_t.KindName(sheet.TeamKind), TextSide.End).Bold();
                });
                if (sheet.Members.Count > 0)
                {
                    body.Item().PaddingVertical(1.5f).Row(r =>
                    {
                        r.RelativeItem().Text(_t.Members).FontColor(DocumentTheme.Ink2);
                        r.RelativeItem(2.4f).Txt(string.Join(Arabic ? "، " : ", ", sheet.Members), TextSide.End).Bold();
                    });
                }
            }));
            row.ConstantItem(16);
            var over = sheet.Rows.Count > sheet.Capacity;
            row.RelativeItem(1f).Background(over ? WarnSoft : DocumentTheme.Ink).Border(over ? 1.1f : 0).BorderColor(Warn).CornerRadius(10).Padding(14).Column(box =>
            {
                var muted = over ? DocumentTheme.Ink2 : DocumentTheme.TotalsMuted;
                var strong = over ? Warn : Colors.White;
                box.Item().Text(_t.Load).FontSize(8).Bold().FontColor(muted);
                box.Item().PaddingTop(4).Row(r =>
                {
                    r.RelativeItem().AlignMiddle().Text(_t.Stops).FontSize(10.5f).FontColor(muted);
                    r.AutoItem().AlignMiddle().Text(DocumentText.Ltr($"{JobCardPage.Number(sheet.Rows.Count)} / {JobCardPage.Number(sheet.Capacity)}"))
                        .FontFamily(DocumentTheme.HeadingFont).FontSize(18).Bold().FontColor(strong);
                });
                if (over)
                {
                    box.Item().PaddingTop(4).Text(_t.OverBooked).FontSize(8.5f).Bold().FontColor(Warn);
                }
            });
        });

    private void RouteTable(IContainer container) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(22);
                c.ConstantColumn(52);
                c.ConstantColumn(56);
                c.ConstantColumn(92);
                c.RelativeColumn(1.1f);
                c.ConstantColumn(74);
                c.RelativeColumn(1.5f);
                c.ConstantColumn(44);
                c.ConstantColumn(30);
            });

            table.Header(header =>
            {
                JobCardPage.HeaderCell(header.Cell(), "#", TextSide.Center);
                JobCardPage.HeaderCell(header.Cell(), _t.Window, TextSide.Start);
                JobCardPage.HeaderCell(header.Cell(), _t.Kind, TextSide.Start);
                JobCardPage.HeaderCell(header.Cell(), _t.Reference, TextSide.Start);
                JobCardPage.HeaderCell(header.Cell(), _t.Customer, TextSide.Start);
                JobCardPage.HeaderCell(header.Cell(), _t.Phone, TextSide.Start);
                JobCardPage.HeaderCell(header.Cell(), _t.Address, TextSide.Start);
                JobCardPage.HeaderCell(header.Cell(), _t.Doors, TextSide.Center);
                JobCardPage.HeaderCell(header.Cell(), _t.Check, TextSide.Center);
            });

            for (var i = 0; i < sheet.Rows.Count; i++)
            {
                var r = sheet.Rows[i];
                var zebra = i % 2 == 1;
                JobCardPage.BodyCell(table.Cell(), zebra).Txt(JobCardPage.Number(i + 1), TextSide.Center).Bold().FontColor(DocumentTheme.Muted);
                JobCardPage.BodyCell(table.Cell(), zebra).Text(_t.WindowName(r.Window)).FontSize(8.5f);
                JobCardPage.BodyCell(table.Cell(), zebra).Text(_t.KindName(r.Kind)).FontSize(8.5f).Bold().FontColor(r.Kind == "service" ? DocumentTheme.Info : DocumentTheme.Ink);
                JobCardPage.BodyCell(table.Cell(), zebra).Text(DocumentText.Ltr(r.Reference)).FontSize(8.5f).Bold();
                JobCardPage.BodyCell(table.Cell(), zebra).Column(c =>
                {
                    c.Item().Text(r.CustomerName).FontSize(9);
                    if (!string.IsNullOrWhiteSpace(r.Notes))
                    {
                        c.Item().PaddingTop(1).Text(r.Notes).FontSize(7.5f).FontColor(DocumentTheme.Muted).ClampLines(2);
                    }
                });
                JobCardPage.BodyCell(table.Cell(), zebra).Text(r.Phone is { } phone ? DocumentText.Ltr(phone) : _t.NotSet).FontSize(8.5f);
                JobCardPage.BodyCell(table.Cell(), zebra).Text(r.Address).FontSize(8.5f);
                JobCardPage.BodyCell(table.Cell(), zebra).Txt(r.Doors is { } doors ? JobCardPage.Number(doors) : _t.NotSet, TextSide.Center).Bold();
                JobCardPage.BodyCell(table.Cell(), zebra).AlignCenter().AlignMiddle().Width(11).Height(11).Border(1).BorderColor(DocumentTheme.Ink2).CornerRadius(2);
            }
        });
}
