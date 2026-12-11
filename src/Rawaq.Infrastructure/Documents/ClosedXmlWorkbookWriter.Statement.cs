using System.Globalization;
using ClosedXML.Excel;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The account statement workbook (spec 20 section 6.2), in the house style of the exports: right to left, a merged charcoal title row, a gray subtitle row, a frozen linen header row with
/// an auto filter, <c>#,##0.000</c> amounts and real dates. Sheet one is the movements, with the opening balance as its first row and a running balance column that is a formula
/// (the previous balance plus the debit minus the credit); sheet two is the summary, whose invoiced and paid figures are <c>SUBTOTAL</c> over the movements, and the orders not invoiced yet.
/// </summary>
internal sealed partial class ClosedXmlWorkbookWriter
{
    private const string MoneyFormat = "#,##0.000";
    private const string MovementsSheet = "الحركات";
    private const string SummarySheet = "الملخص";
    private const int FirstMovementRow = 5;

    public byte[] WriteStatement(StatementDocument document, WorkbookInfo info)
    {
        var t = DocumentText.For(DocumentLanguage.Ar);
        using var workbook = new XLWorkbook();
        var title = $"{t.Statement} - {document.Customer.Name}";
        workbook.Properties.Title = title;
        workbook.Properties.Author = info.CompanyName;
        workbook.Properties.Company = info.CompanyName;
        workbook.Properties.Subject = document.Customer.Name;
        workbook.Properties.Created = info.ExportedAt.UtcDateTime;

        var movements = workbook.AddWorksheet(MovementsSheet);
        var lastRow = WriteMovements(movements, document, info, t);
        var summary = workbook.AddWorksheet(SummarySheet);
        WriteSummary(summary, document, info, t, lastRow);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void StartSheet(IXLWorksheet sheet)
    {
        sheet.RightToLeft = true;
        sheet.Style.Font.FontName = BodyFont;
        sheet.Style.Font.FontSize = 11;
        sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.ShowGridLines = false;
    }

    private static void TitleRows(IXLWorksheet sheet, int columns, string title, string subtitle)
    {
        var top = sheet.Range(1, 1, 1, columns).Merge();
        top.Value = title;
        top.Style.Fill.BackgroundColor = Ink;
        top.Style.Font.FontColor = Linen;
        top.Style.Font.FontName = HeadingFont;
        top.Style.Font.FontSize = 15;
        top.Style.Font.Bold = true;
        top.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        top.Style.Alignment.Indent = 1;
        sheet.Row(1).Height = 32;

        var sub = sheet.Range(2, 1, 2, columns).Merge();
        sub.Value = subtitle;
        sub.Style.Fill.BackgroundColor = Card;
        sub.Style.Font.FontColor = Muted;
        sub.Style.Font.FontSize = 10;
        sub.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        sub.Style.Alignment.Indent = 1;
        sheet.Row(2).Height = 20;
    }

    private static void StatementHeader(IXLWorksheet sheet, int row, (string Title, bool Number)[] columns)
    {
        for (var c = 0; c < columns.Length; c++)
        {
            var cell = sheet.Cell(row, c + 1);
            cell.Value = columns[c].Title;
            cell.Style.Alignment.Horizontal = columns[c].Number ? XLAlignmentHorizontalValues.Left : XLAlignmentHorizontalValues.Right;
            cell.Style.Alignment.WrapText = true;
        }

        var header = sheet.Range(row, 1, row, columns.Length);
        header.Style.Fill.BackgroundColor = HeaderFill;
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = Ink;
        header.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        header.Style.Border.BottomBorderColor = Ink;
        sheet.Row(row).Height = 26;
    }

    private static string Subtitle(StatementDocument document, WorkbookInfo info)
    {
        var exported = info.ExportedAt.ToOffset(KuwaitOffset).ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        var by = string.IsNullOrWhiteSpace(info.UserName) ? string.Empty : $" بواسطة {info.UserName}";
        var project = document.Project is { } p ? $"المشروع: {p.No} {p.Name}   |   " : string.Empty;
        return $"{project}الفترة: {DocumentText.DateText(document.From)} - {DocumentText.DateText(document.To)}   |   صدر {exported}{by}";
    }

    /// <summary>Returns the last row of the movements (the first movement row minus one when there is none).</summary>
    private static int WriteMovements(IXLWorksheet sheet, StatementDocument document, WorkbookInfo info, DocumentText t)
    {
        StartSheet(sheet);
        (string Title, bool Number)[] columns =
        [
            (t.Date, false), (t.TypeColumn, false), (t.Reference, false), (t.OrderNo, false), (t.Project, false), (t.PhaseColumn, false), (t.Debit, true), (t.Credit, true), (t.Balance, true),
        ];
        TitleRows(sheet, columns.Length, $"{info.CompanyName} — {t.Statement}: {document.Customer.Name}", Subtitle(document, info));
        StatementHeader(sheet, 3, columns);

        // Row 4: the opening balance, the start of the running balance.
        sheet.Cell(4, 1).Value = document.From.ToDateTime(TimeOnly.MinValue);
        sheet.Cell(4, 2).Value = t.OpeningBalance;
        sheet.Cell(4, 9).Value = document.Opening;
        var opening = sheet.Range(4, 1, 4, columns.Length);
        opening.Style.Fill.BackgroundColor = TotalsFill;
        opening.Style.Font.Bold = true;
        opening.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        opening.Style.Border.BottomBorderColor = Soft;

        for (var i = 0; i < document.Lines.Count; i++)
        {
            var line = document.Lines[i];
            var row = FirstMovementRow + i;
            sheet.Cell(row, 1).Value = line.Date.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(row, 2).Value = line.Kind switch
            {
                StatementLineKind.Invoice => t.InvoiceLine,
                StatementLineKind.Payment => t.PaymentLine,
                _ => t.RetentionReleaseLine,
            };
            sheet.Cell(row, 3).Value = line.Ref;
            sheet.Cell(row, 4).Value = line.OrderNo ?? string.Empty;
            sheet.Cell(row, 5).Value = line.ProjectNo ?? string.Empty;
            sheet.Cell(row, 6).Value = line.Phase ?? string.Empty;
            if (line.Debit != 0m)
            {
                sheet.Cell(row, 7).Value = line.Debit;
            }

            if (line.Credit != 0m)
            {
                sheet.Cell(row, 8).Value = line.Credit;
            }

            // The running balance: the balance of the row above, plus the debit, minus the credit.
            sheet.Cell(row, 9).FormulaA1 = $"I{row - 1}+G{row}-H{row}";

            var range = sheet.Range(row, 1, row, columns.Length);
            range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            range.Style.Border.BottomBorderColor = Soft;
            if (line.Kind == StatementLineKind.RetentionRelease)
            {
                range.Style.Fill.BackgroundColor = Soft;
                range.Style.Font.Bold = true;
            }
            else if (i % 2 == 1)
            {
                range.Style.Fill.BackgroundColor = Zebra;
            }
        }

        var last = FirstMovementRow + document.Lines.Count - 1;
        sheet.Range(4, 1, Math.Max(last, 4), 1).Style.NumberFormat.Format = "yyyy/mm/dd";
        sheet.Range(4, 1, Math.Max(last, 4), 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        sheet.Range(4, 7, Math.Max(last, 4) + 2, 9).Style.NumberFormat.Format = MoneyFormat;
        sheet.Range(4, 7, Math.Max(last, 4) + 2, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

        // The totals follow the filter; the closing balance is the last running balance.
        var totals = last + 1;
        var totalsRange = sheet.Range(totals, 1, totals, columns.Length);
        totalsRange.Style.Fill.BackgroundColor = TotalsFill;
        totalsRange.Style.Font.Bold = true;
        totalsRange.Style.Border.TopBorder = XLBorderStyleValues.Medium;
        totalsRange.Style.Border.TopBorderColor = Ink;
        sheet.Row(totals).Height = 24;
        sheet.Cell(totals, 1).Value = "المجموع (يتبع الفلتر)";
        if (document.Lines.Count > 0)
        {
            sheet.Cell(totals, 7).FormulaA1 = $"SUBTOTAL(9,G{FirstMovementRow}:G{last})";
            sheet.Cell(totals, 8).FormulaA1 = $"SUBTOTAL(9,H{FirstMovementRow}:H{last})";
        }

        var closing = totals + 1;
        var closingRange = sheet.Range(closing, 1, closing, columns.Length);
        closingRange.Style.Fill.BackgroundColor = Ink;
        closingRange.Style.Font.FontColor = Linen;
        closingRange.Style.Font.Bold = true;
        sheet.Row(closing).Height = 26;
        sheet.Cell(closing, 1).Value = t.ClosingBalance;
        sheet.Cell(closing, 9).FormulaA1 = $"I{Math.Max(last, 4)}";

        var widths = new double[] { 13, 15, 19, 20, 18, 18, 15, 15, 17 };
        for (var c = 0; c < widths.Length; c++)
        {
            sheet.Column(c + 1).Width = widths[c];
        }

        sheet.SheetView.FreezeRows(3);
        sheet.Range(3, 1, Math.Max(last, 4), columns.Length).SetAutoFilter();
        SetupPrint(sheet, info);
        return last;
    }

    private static void WriteSummary(IXLWorksheet sheet, StatementDocument document, WorkbookInfo info, DocumentText t, int lastMovementRow)
    {
        StartSheet(sheet);
        TitleRows(sheet, 6, $"{info.CompanyName} — {t.Summary}: {document.Customer.Name}", Subtitle(document, info));
        StatementHeader(sheet, 3, [("البند", false), ("القيمة", true)]);

        var rows = new List<(string Label, Action<IXLCell> Value)>
        {
            (t.Customer, c => c.Value = document.Customer.Name),
            (t.Project, c => c.Value = document.Project is { } p ? $"{p.No} {p.Name}" : "كل المشاريع"),
            ("من", c => c.Value = document.From.ToDateTime(TimeOnly.MinValue)),
            ("إلى", c => c.Value = document.To.ToDateTime(TimeOnly.MinValue)),
        };
        var row = 4;
        foreach (var (label, value) in rows)
        {
            sheet.Cell(row, 1).Value = label;
            value(sheet.Cell(row, 2));
            sheet.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            if (label is "من" or "إلى")
            {
                sheet.Cell(row, 2).Style.NumberFormat.Format = "yyyy/mm/dd";
            }

            row++;
        }

        var opening = row++;
        sheet.Cell(opening, 1).Value = t.OpeningBalance;
        sheet.Cell(opening, 2).Value = document.Opening;
        var invoiced = row++;
        sheet.Cell(invoiced, 1).Value = t.Invoiced;
        var paid = row++;
        sheet.Cell(paid, 1).Value = t.Paid;
        if (document.Lines.Count > 0)
        {
            var movements = $"'{MovementsSheet}'!";
            sheet.Cell(invoiced, 2).FormulaA1 = $"SUBTOTAL(9,{movements}G{FirstMovementRow}:G{lastMovementRow})";
            sheet.Cell(paid, 2).FormulaA1 = $"SUBTOTAL(9,{movements}H{FirstMovementRow}:H{lastMovementRow})";
        }
        else
        {
            sheet.Cell(invoiced, 2).Value = 0m;
            sheet.Cell(paid, 2).Value = 0m;
        }

        var closing = row++;
        sheet.Cell(closing, 1).Value = t.ClosingBalance;
        sheet.Cell(closing, 2).FormulaA1 = $"B{opening}+B{invoiced}-B{paid}";
        var held = row++;
        sheet.Cell(held, 1).Value = t.Retention;
        sheet.Cell(held, 2).Value = document.Summary.RetentionHeld;
        var due = row++;
        sheet.Cell(due, 1).Value = t.DueNow;
        sheet.Cell(due, 2).FormulaA1 = $"MAX(0,B{closing}-B{held})";

        sheet.Range(opening, 2, due, 2).Style.NumberFormat.Format = MoneyFormat;
        sheet.Range(opening, 2, due, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        var body = sheet.Range(4, 1, due, 2);
        body.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        body.Style.Border.BottomBorderColor = Soft;
        var closingRange = sheet.Range(closing, 1, closing, 2);
        closingRange.Style.Font.Bold = true;
        closingRange.Style.Fill.BackgroundColor = TotalsFill;
        var dueRange = sheet.Range(due, 1, due, 2);
        dueRange.Style.Font.Bold = true;
        dueRange.Style.Font.FontColor = Linen;
        dueRange.Style.Fill.BackgroundColor = Ink;
        sheet.Row(due).Height = 26;

        if (document.Uninvoiced.Count > 0)
        {
            var start = due + 2;
            var label = sheet.Range(start, 1, start, 6).Merge();
            label.Value = $"{t.Uninvoiced} — {t.UninvoicedNote}";
            label.Style.Font.Bold = true;
            label.Style.Font.FontColor = Muted;
            label.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            StatementHeader(sheet, start + 1, [(t.OrderNo, false), (t.OrderDate, false), (t.Project, false), (t.PhaseColumn, false), (t.Total, true), (t.Paid, true)]);
            for (var i = 0; i < document.Uninvoiced.Count; i++)
            {
                var o = document.Uninvoiced[i];
                var r = start + 2 + i;
                sheet.Cell(r, 1).Value = o.OrderNo;
                sheet.Cell(r, 2).Value = o.OrderDate.ToDateTime(TimeOnly.MinValue);
                sheet.Cell(r, 2).Style.NumberFormat.Format = "yyyy/mm/dd";
                sheet.Cell(r, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                sheet.Cell(r, 3).Value = o.ProjectNo ?? string.Empty;
                sheet.Cell(r, 4).Value = o.Phase ?? string.Empty;
                sheet.Cell(r, 5).Value = o.Total;
                sheet.Cell(r, 6).Value = o.Paid;
                sheet.Range(r, 5, r, 6).Style.NumberFormat.Format = MoneyFormat;
                sheet.Range(r, 5, r, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                var range = sheet.Range(r, 1, r, 6);
                range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                range.Style.Border.BottomBorderColor = Soft;
                if (i % 2 == 1)
                {
                    range.Style.Fill.BackgroundColor = Zebra;
                }
            }
        }

        var widths = new double[] { 26, 22, 18, 20, 16, 16 };
        for (var c = 0; c < widths.Length; c++)
        {
            sheet.Column(c + 1).Width = widths[c];
        }

        sheet.SheetView.FreezeRows(3);
        sheet.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.PagesWide = 1;
        sheet.PageSetup.PagesTall = 0;
        sheet.PageSetup.Footer.Center.AddText(info.CompanyName, XLHFOccurrence.AllPages);
        sheet.PageSetup.Footer.Right.AddText("&P / &N", XLHFOccurrence.AllPages);
    }
}
