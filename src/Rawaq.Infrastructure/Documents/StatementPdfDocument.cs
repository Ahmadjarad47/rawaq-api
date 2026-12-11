using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The account statement of a customer, A4 portrait (spec 20 section 6.1): the header of the invoice (logo and company on one side, the title, the period and the issue date on the other),
/// the customer card and the project card, the charcoal summary strip (invoiced, paid, retention, due now), the movements table with the opening and the closing balance, the orders
/// that are not invoiced yet, and the footer of the invoice with the review line. The movements are cut into pages by row count, and every page after the first starts with the balance
/// brought forward, so a page is readable by itself; the header of the table repeats too.
/// </summary>
public sealed class StatementPdfDocument(StatementDocument statement) : IDocument
{
    private const float PageMargin = 34;
    private const int FirstPageRows = 10;
    private const int NextPageRows = 24;

    private readonly DocumentText _t = DocumentText.For(statement.Language);

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{_t.Statement} {statement.Customer.Name}",
        Author = _t.CompanyName(statement.Company),
        Creator = "Rawaq",
        Subject = statement.Customer.Name,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(PageMargin);
            page.DefaultTextStyle(x => x.FontFamily(DocumentTheme.BodyFont).FontSize(9.5f).FontColor(DocumentTheme.Ink));
            if (statement.Language == DocumentLanguage.Ar)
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
                column.Item().PaddingTop(14).Element(SummaryStrip);
                column.Item().PaddingTop(16).Element(Movements);
                if (statement.Uninvoiced.Count > 0)
                {
                    column.Item().PaddingTop(18).ShowEntire().Element(Uninvoiced);
                }
            });
            page.Footer().Element(Footer);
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
                    info.Item().Text(_t.CompanyName(statement.Company)).FontFamily(DocumentTheme.HeadingFont).FontSize(14.5f).Bold();
                    if (_t.CompanyAddress(statement.Company) is { Length: > 0 } address)
                    {
                        info.Item().PaddingTop(2).Text(address).FontSize(8.5f).FontColor(DocumentTheme.Muted).LineHeight(1.5f);
                    }

                    if (statement.Company.CrNo is { Length: > 0 } cr)
                    {
                        info.Item().Text($"{_t.CommercialRegister}: {cr}").FontSize(8.5f).FontColor(DocumentTheme.Muted);
                    }
                });
            });

            row.RelativeItem().Column(title =>
            {
                title.Item().Txt(_t.Statement, TextSide.End).FontFamily(_t.Arabic ? DocumentTheme.BodyFont : DocumentTheme.HeadingFont).FontSize(_t.Arabic ? 27 : 25).Bold();
                title.Item().PaddingTop(7).ToEnd(c => c.Table(meta =>
                {
                    meta.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(64);
                        cols.ConstantColumn(112);
                    });
                    MetaRow(meta, _t.Period, DocumentText.DateText(statement.From) + " – " + DocumentText.DateText(statement.To));
                    MetaRow(meta, _t.IssueDate, DocumentText.DateText(statement.IssueDate));
                }));
            });
        });

    private static void MetaRow(TableDescriptor table, string label, string value)
    {
        table.Cell().PaddingVertical(1).Text(label).FontSize(8.5f).FontColor(DocumentTheme.Ink2);
        table.Cell().PaddingVertical(1).Text(DocumentText.Ltr(value)).FontSize(8.5f).Bold();
    }

    private void Cards(IContainer container) =>
        container.Row(row =>
        {
            row.RelativeItem().Element(c => Card(c, _t.Customer, card =>
            {
                card.Item().PaddingBottom(4).Text(statement.Customer.Name).FontFamily(DocumentTheme.BodyFont).FontSize(12.5f).Bold();
                CardRow(card, _t.CustomerType, statement.CustomerTypeName);
                if (statement.Customer.Phone is { Length: > 0 } phone)
                {
                    CardRow(card, _t.Phone, DocumentText.Ltr(phone));
                }

                if (statement.Customer.PaymentTermsDays > 0)
                {
                    CardRow(card, _t.PaymentTerms, statement.Customer.PaymentTermsDays.ToString(CultureInfo.InvariantCulture) + " " + _t.Days);
                }
            }));

            if (statement.Project is { } project)
            {
                row.ConstantItem(14);
                row.RelativeItem().Element(c => Card(c, _t.Project, card =>
                {
                    card.Item().PaddingBottom(4).Row(r =>
                    {
                        r.RelativeItem().Text(project.Name).FontFamily(DocumentTheme.BodyFont).FontSize(12.5f).Bold();
                        r.AutoItem().Background(DocumentTheme.InfoSoft).PaddingVertical(1.5f).PaddingHorizontal(8)
                            .Text(_t.ProjectStatusName(project.Status)).FontSize(8.5f).Bold().FontColor(DocumentTheme.Info);
                    });
                    CardRow(card, _t.ProjectNo, project.No);
                    CardRow(card, _t.ProjectSite, project.Site);
                    CardRow(card, _t.RetentionPercent, project.RetentionPercent.ToString("0.##", CultureInfo.InvariantCulture) + "%");
                }));
            }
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

    /// <summary>The strip of four figures on charcoal; the last one, what is due now, is turned around (linen on the strip) so it is the first thing the eye finds.</summary>
    private void SummaryStrip(IContainer container) =>
        container.Background(DocumentTheme.Ink).CornerRadius(10).Row(row =>
        {
            row.RelativeItem().Element(c => Figure(c, _t.Invoiced, statement.Summary.Invoiced, false));
            row.RelativeItem().Element(c => Figure(c, _t.Paid, statement.Summary.Paid, false));
            row.RelativeItem().Element(c => Figure(c, _t.Retention, statement.Summary.RetentionHeld, false));
            row.RelativeItem(1.25f).Padding(5).Element(c => Figure(c, _t.DueNow, statement.Summary.DueNow, true));
        });

    private void Figure(IContainer container, string label, decimal amount, bool highlight)
    {
        var box = highlight ? container.Background(DocumentTheme.Linen).CornerRadius(7) : container;
        box.PaddingVertical(12).PaddingHorizontal(14).Column(column =>
        {
            column.Item().Txt(label, TextSide.Start).FontSize(9).FontColor(highlight ? DocumentTheme.Muted : DocumentTheme.TotalsMuted);
            column.Item().PaddingTop(4).Txt(DocumentText.Money(amount), TextSide.Start)
                .FontFamily(DocumentTheme.HeadingFont).FontSize(highlight ? 16 : 13.5f).Bold().FontColor(highlight ? DocumentTheme.Ink : DocumentTheme.Linen);
            column.Item().PaddingTop(1).Txt(_t.Currency, TextSide.Start).FontSize(8).FontColor(highlight ? DocumentTheme.Muted : DocumentTheme.TotalsMuted);
        });
    }

    private void Movements(IContainer container)
    {
        if (statement.Lines.Count == 0)
        {
            container.Column(column =>
            {
                column.Item().Element(c => OneTable(c, [], carriedFrom: null, opening: true, closing: true));
                column.Item().PaddingTop(10).Txt(_t.NoMovements, TextSide.Center).FontColor(DocumentTheme.Muted);
            });
            return;
        }

        // The movements are cut by row count: the first page holds fewer (it carries the header, the cards and the strip). A page after the first starts with the carried balance.
        var chunks = new List<IReadOnlyList<StatementLine>>();
        var taken = 0;
        while (taken < statement.Lines.Count)
        {
            var size = chunks.Count == 0 ? FirstPageRows : NextPageRows;
            chunks.Add([.. statement.Lines.Skip(taken).Take(size)]);
            taken += size;
        }

        container.Column(column =>
        {
            for (var i = 0; i < chunks.Count; i++)
            {
                var index = i;
                var carried = i == 0 ? (decimal?)null : chunks[i - 1][^1].Balance;
                var item = column.Item();
                if (i > 0)
                {
                    item.PageBreak();
                    item = column.Item();
                }

                item.Element(c => OneTable(c, chunks[index], carried, opening: index == 0, closing: index == chunks.Count - 1));
            }
        });
    }

    private void OneTable(IContainer container, IReadOnlyList<StatementLine> lines, decimal? carriedFrom, bool opening, bool closing) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(60);
                c.ConstantColumn(88);
                c.RelativeColumn(1);
                c.ConstantColumn(68);
                c.ConstantColumn(68);
                c.ConstantColumn(78);
            });

            table.Header(header =>
            {
                HeaderCell(header.Cell(), _t.Date);
                HeaderCell(header.Cell(), _t.Reference);
                HeaderCell(header.Cell(), _t.Description);
                HeaderCell(header.Cell(), _t.Debit, end: true);
                HeaderCell(header.Cell(), _t.Credit, end: true);
                HeaderCell(header.Cell(), _t.Balance, end: true);
            });

            if (carriedFrom is { } carried)
            {
                SpecialRow(table, _t.BroughtForward, carried, DocumentTheme.HeaderTint, bold: false);
            }
            else if (opening)
            {
                SpecialRow(table, _t.OpeningBalance, statement.Opening, DocumentTheme.HeaderTint, bold: true);
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Kind == StatementLineKind.RetentionRelease)
                {
                    ReleaseRow(table, line);
                    continue;
                }

                var zebra = i % 2 == 1;
                BodyCell(table.Cell(), zebra).Txt(DocumentText.DateText(line.Date), TextSide.Start).FontSize(9);
                BodyCell(table.Cell(), zebra).Txt(line.Ref, TextSide.Start).FontSize(9);
                BodyCell(table.Cell(), zebra).Column(text =>
                {
                    var kind = line.Kind == StatementLineKind.Invoice ? _t.InvoiceLine : _t.PaymentLine;
                    text.Item().Text(string.IsNullOrEmpty(line.OrderNo) ? kind : $"{kind} · {line.OrderNo}").Bold();
                    var detail = string.Join(" · ", new[] { line.Phase, line.ProjectNo }.Where(x => !string.IsNullOrEmpty(x)));
                    if (detail.Length > 0)
                    {
                        text.Item().PaddingTop(1).Text(detail).FontSize(8).FontColor(DocumentTheme.Muted);
                    }
                });
                AmountCell(BodyCell(table.Cell(), zebra), line.Debit);
                AmountCell(BodyCell(table.Cell(), zebra), line.Credit);
                BodyCell(table.Cell(), zebra).Txt(DocumentText.Ltr(DocumentText.Money(line.Balance)), TextSide.End).Bold();
            }

            if (closing)
            {
                var closingBalance = lines.Count > 0 ? lines[^1].Balance : statement.Opening;
                SpecialRow(table, _t.ClosingBalance, closingBalance, DocumentTheme.Ink, bold: true, dark: true);
            }
        });

    /// <summary>The opening, the carried and the closing balance: one wide label and the figure under the balance column.</summary>
    private static void SpecialRow(TableDescriptor table, string label, decimal balance, Color background, bool bold, bool dark = false)
    {
        var text = dark ? Colors.White : DocumentTheme.Ink;
        var cell = table.Cell().ColumnSpan(5).Background(background).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(7).PaddingHorizontal(8);
        var span = cell.Txt(label, TextSide.Start).FontColor(text);
        if (bold)
        {
            span.Bold();
        }

        var amount = table.Cell().Background(background).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(7).PaddingHorizontal(8)
            .Txt(DocumentText.Ltr(DocumentText.Money(balance)), TextSide.End).FontColor(text);
        if (bold)
        {
            amount.Bold();
        }
    }

    /// <summary>A release of retention: the dark linen row with a small mark and no amount.</summary>
    private void ReleaseRow(TableDescriptor table, StatementLine line)
    {
        IContainer Cell() => table.Cell().Background(DocumentTheme.Soft).BorderBottom(0.75f).BorderColor(DocumentTheme.TotalsMuted).PaddingVertical(7).PaddingHorizontal(8);

        Cell().Txt(DocumentText.DateText(line.Date), TextSide.Start).FontSize(9);
        Cell().Txt(line.Ref, TextSide.Start).FontSize(9);
        Cell().Row(r =>
        {
            r.AutoItem().PaddingTop(3.5f).PaddingHorizontal(3).Width(7).Height(7).Rotate(45).Background(DocumentTheme.Ink2);
            r.RelativeItem().PaddingHorizontal(4).Text($"{_t.RetentionReleaseLine} · {line.ProjectNo}").Bold();
        });
        Cell().Txt("–", TextSide.End).FontColor(DocumentTheme.Muted);
        Cell().Txt("–", TextSide.End).FontColor(DocumentTheme.Muted);
        Cell().Txt(DocumentText.Ltr(DocumentText.Money(line.Balance)), TextSide.End).Bold();
    }

    private static void AmountCell(IContainer cell, decimal amount)
    {
        if (amount == 0m)
        {
            cell.Txt("–", TextSide.End).FontColor(DocumentTheme.Muted);
            return;
        }

        cell.Txt(DocumentText.Money(amount), TextSide.End);
    }

    private static void HeaderCell(IContainer cell, string text, bool end = false)
    {
        var box = cell.Background(DocumentTheme.Ink).PaddingVertical(7).PaddingHorizontal(8);
        box.Txt(text, end ? TextSide.End : TextSide.Start).FontSize(8.5f).Bold().FontColor(DocumentTheme.Linen);
    }

    private static IContainer BodyCell(IContainer cell, bool zebra) =>
        cell.Background(zebra ? DocumentTheme.Zebra : Colors.White).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(7).PaddingHorizontal(8);

    private void Uninvoiced(IContainer container) =>
        container.Column(column =>
        {
            column.Item().PaddingBottom(2).Text(_t.Uninvoiced).FontSize(9.5f).Bold().FontColor(DocumentTheme.Ink2);
            column.Item().PaddingBottom(6).Text(_t.UninvoicedNote).FontSize(8).FontColor(DocumentTheme.Muted);
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(60);
                    c.ConstantColumn(100);
                    c.RelativeColumn(1);
                    c.ConstantColumn(72);
                    c.ConstantColumn(72);
                });
                table.Header(h =>
                {
                    SmallHeader(h.Cell(), _t.OrderDate);
                    SmallHeader(h.Cell(), _t.OrderNo);
                    SmallHeader(h.Cell(), _t.Description);
                    SmallHeader(h.Cell(), _t.Total, end: true);
                    SmallHeader(h.Cell(), _t.Paid, end: true);
                });
                foreach (var o in statement.Uninvoiced)
                {
                    SmallCell(table.Cell()).Txt(DocumentText.DateText(o.OrderDate), TextSide.Start).FontSize(8.5f);
                    SmallCell(table.Cell()).Txt(o.OrderNo, TextSide.Start).FontSize(8.5f);
                    SmallCell(table.Cell()).Txt(string.Join(" · ", new[] { o.Phase, o.ProjectNo }.Where(x => !string.IsNullOrEmpty(x))), TextSide.Start).FontSize(8.5f).FontColor(DocumentTheme.Muted);
                    SmallCell(table.Cell()).Txt(DocumentText.Money(o.Total), TextSide.End).FontSize(8.5f);
                    SmallCell(table.Cell()).Txt(DocumentText.Money(o.Paid), TextSide.End).FontSize(8.5f);
                }
            });
        });

    private static void SmallHeader(IContainer cell, string text, bool end = false)
    {
        var box = cell.Background(DocumentTheme.HeaderTint).BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(5).PaddingHorizontal(6);
        box.Txt(text, end ? TextSide.End : TextSide.Start).FontSize(8).Bold().FontColor(DocumentTheme.Muted);
    }

    private static IContainer SmallCell(IContainer cell) =>
        cell.BorderBottom(0.75f).BorderColor(DocumentTheme.Soft).PaddingVertical(4.5f).PaddingHorizontal(6);

    private void Footer(IContainer container) =>
        container.BorderTop(0.75f).BorderColor(DocumentTheme.Line).PaddingTop(8).Row(row =>
        {
            row.RelativeItem(1.6f).Column(notes =>
            {
                if (_t.CompanyNote(statement.Company) is { Length: > 0 } note)
                {
                    notes.Item().Text(note).FontSize(8).FontColor(DocumentTheme.Muted).LineHeight(1.6f);
                }

                notes.Item().PaddingTop(2).Text(_t.StatementNote).FontSize(8).FontColor(DocumentTheme.Muted).LineHeight(1.6f);
            });
            row.ConstantItem(16);
            row.RelativeItem(1f).Column(contacts =>
            {
                contacts.Item().Row(r =>
                {
                    r.RelativeItem();
                    r.AutoItem().Text(DocumentText.Ltr(statement.Contact.Phone)).FontSize(8).FontColor(DocumentTheme.Muted);
                    if (!string.IsNullOrWhiteSpace(statement.Contact.Whatsapp))
                    {
                        r.AutoItem().PaddingHorizontal(4).Text("·").FontSize(8).FontColor(DocumentTheme.Muted);
                        r.AutoItem().PaddingHorizontal(2).Text(_t.Whatsapp).FontSize(8).FontColor(DocumentTheme.Muted);
                        r.AutoItem().Text(DocumentText.Ltr("+" + statement.Contact.Whatsapp)).FontSize(8).FontColor(DocumentTheme.Muted);
                    }
                });
                contacts.Item().Txt(DocumentText.Ltr(statement.Contact.Email), TextSide.End).FontSize(8).FontColor(DocumentTheme.Muted);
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
