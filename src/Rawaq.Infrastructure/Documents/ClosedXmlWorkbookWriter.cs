using System.Globalization;
using ClosedXML.Excel;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Common.Export;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The designed Excel file of an export (spec 13 section 6.3, preview 13-documents-preview.html): a right-to-left sheet, a merged charcoal title row, a gray subtitle row
/// (filters, export time in Kuwait, the user), a frozen linen header row with an auto filter, widths fitted to the content, real numbers and dates, colored status cells,
/// a SUBTOTAL totals row that follows the filter, and print setup (one page wide, landscape, repeated header).
/// </summary>
internal sealed partial class ClosedXmlWorkbookWriter : IWorkbookWriter
{
    private const int TitleRow = 1;
    private const int SubtitleRow = 2;
    private const int HeaderRow = 3;
    private const string BodyFont = "Tajawal";
    private const string HeadingFont = "Noto Kufi Arabic";
    private static readonly TimeSpan KuwaitOffset = TimeSpan.FromHours(3);

    private static readonly XLColor Ink = XLColor.FromHtml("#1C1C1A");
    private static readonly XLColor Linen = XLColor.FromHtml("#F2EDE4");
    private static readonly XLColor Muted = XLColor.FromHtml("#6B6A64");
    private static readonly XLColor Card = XLColor.FromHtml("#FAF8F3");
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#E5DFD2");
    private static readonly XLColor Zebra = XLColor.FromHtml("#FCFBF8");
    private static readonly XLColor Soft = XLColor.FromHtml("#EBE6DC");
    private static readonly XLColor TotalsFill = XLColor.FromHtml("#EFE9DE");

    public byte[] Write(ExportTable table, WorkbookInfo info)
    {
        using var workbook = new XLWorkbook();
        workbook.Properties.Title = table.Title;
        workbook.Properties.Author = info.CompanyName;
        workbook.Properties.Company = info.CompanyName;
        workbook.Properties.Subject = table.Title;
        workbook.Properties.Created = info.ExportedAt.UtcDateTime;

        var sheet = workbook.AddWorksheet(SheetName(table.Title));
        sheet.RightToLeft = true;
        sheet.Style.Font.FontName = BodyFont;
        sheet.Style.Font.FontSize = 11;
        sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.ShowGridLines = false;

        var columns = table.Columns.Count;
        var firstData = HeaderRow + 1;
        var lastData = HeaderRow + table.Rows.Count;

        WriteTitleRows(sheet, table, info, columns);
        WriteHeader(sheet, table);
        for (var r = 0; r < table.Rows.Count; r++)
        {
            WriteRow(sheet, table, table.Rows[r], firstData + r, zebra: r % 2 == 1);
        }

        if (table.Rows.Count > 0)
        {
            WriteTotals(sheet, table, firstData, lastData);
        }

        FitWidths(sheet, table);
        sheet.SheetView.FreezeRows(HeaderRow);
        sheet.Range(HeaderRow, 1, Math.Max(lastData, HeaderRow), columns).SetAutoFilter();
        SetupPrint(sheet, info);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteTitleRows(IXLWorksheet sheet, ExportTable table, WorkbookInfo info, int columns)
    {
        var title = sheet.Range(TitleRow, 1, TitleRow, columns).Merge();
        title.Value = $"{info.CompanyName} — {table.Title}";
        title.Style.Fill.BackgroundColor = Ink;
        title.Style.Font.FontColor = Linen;
        title.Style.Font.FontName = HeadingFont;
        title.Style.Font.FontSize = 15;
        title.Style.Font.Bold = true;
        title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        title.Style.Alignment.Indent = 1;
        sheet.Row(TitleRow).Height = 32;

        var exported = info.ExportedAt.ToOffset(KuwaitOffset).ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        var by = string.IsNullOrWhiteSpace(info.UserName) ? string.Empty : $" بواسطة {info.UserName}";
        var subtitle = sheet.Range(SubtitleRow, 1, SubtitleRow, columns).Merge();
        subtitle.Value = $"{table.Filters}   |   صدر {exported}{by}";
        subtitle.Style.Fill.BackgroundColor = Card;
        subtitle.Style.Font.FontColor = Muted;
        subtitle.Style.Font.FontSize = 10;
        subtitle.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        subtitle.Style.Alignment.Indent = 1;
        sheet.Row(SubtitleRow).Height = 20;
    }

    private static void WriteHeader(IXLWorksheet sheet, ExportTable table)
    {
        for (var c = 0; c < table.Columns.Count; c++)
        {
            var cell = sheet.Cell(HeaderRow, c + 1);
            cell.Value = table.Columns[c].Title;
            cell.Style.Alignment.Horizontal = IsNumeric(table.Columns[c].Type) ? XLAlignmentHorizontalValues.Left : XLAlignmentHorizontalValues.Right;
            cell.Style.Alignment.WrapText = true;
        }

        var header = sheet.Range(HeaderRow, 1, HeaderRow, table.Columns.Count);
        header.Style.Fill.BackgroundColor = HeaderFill;
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = Ink;
        header.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        header.Style.Border.BottomBorderColor = Ink;
        sheet.Row(HeaderRow).Height = 26;
    }

    private static void WriteRow(IXLWorksheet sheet, ExportTable table, IReadOnlyList<object?> values, int row, bool zebra)
    {
        for (var c = 0; c < table.Columns.Count; c++)
        {
            var column = table.Columns[c];
            var cell = sheet.Cell(row, c + 1);
            var value = values[c];
            switch (value)
            {
                case null:
                    break;
                case ExportStatus status:
                    cell.Value = status.Label;
                    StyleStatus(cell, status.Tone);
                    break;
                case ExportToned toned:
                    cell.Value = column.Type == ExportColumnType.Percent ? toned.Value / 100m : toned.Value;
                    StyleTone(cell, toned.Tone);
                    break;
                case decimal d when column.Type == ExportColumnType.Percent:
                    cell.Value = d / 100m;
                    break;
                case decimal d:
                    cell.Value = d;
                    break;
                case int i:
                    cell.Value = i;
                    break;
                case long l:
                    cell.Value = l;
                    break;
                case DateOnly date:
                    cell.Value = date.ToDateTime(TimeOnly.MinValue);
                    break;
                case DateTimeOffset instant:
                    cell.Value = instant.ToOffset(KuwaitOffset).DateTime;
                    break;
                default:
                    cell.SetValue(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
                    break;
            }

            cell.Style.NumberFormat.Format = column.Type switch
            {
                ExportColumnType.Money => "#,##0.000",
                ExportColumnType.Number => "#,##0.###",
                ExportColumnType.Count => "#,##0",
                ExportColumnType.Percent => "0.00%",
                ExportColumnType.Date => "yyyy/mm/dd",
                ExportColumnType.DateTime => "yyyy/mm/dd hh:mm",
                _ => "@",
            };
            if (IsNumeric(column.Type) || column.Type is ExportColumnType.Date or ExportColumnType.DateTime)
            {
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            }
        }

        var range = sheet.Range(row, 1, row, table.Columns.Count);
        range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        range.Style.Border.BottomBorderColor = Soft;
        if (zebra)
        {
            // The status cells keep their own fill.
            for (var c = 0; c < table.Columns.Count; c++)
            {
                if (table.Rows[row - HeaderRow - 1][c] is not (ExportStatus { Tone: not ExportTone.Neutral } or ExportToned { Tone: not ExportTone.Neutral }))
                {
                    sheet.Cell(row, c + 1).Style.Fill.BackgroundColor = Zebra;
                }
            }
        }
    }

    private static void StyleStatus(IXLCell cell, ExportTone tone)
    {
        StyleTone(cell, tone);
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    /// <summary>The colors of a tone on a cell (bold text on a soft fill); a toned number keeps its own alignment.</summary>
    private static void StyleTone(IXLCell cell, ExportTone tone)
    {
        var (text, fill) = tone switch
        {
            ExportTone.Ok => ("#2F8A62", "#E1F1E8"),
            ExportTone.Info => ("#3E7EB6", "#E4EEF8"),
            ExportTone.Warn => ("#9A6A12", "#FBF0D9"),
            ExportTone.Bad => ("#C8493D", "#FBE9E6"),
            _ => ("#6B6A64", "#EBE6DC"),
        };
        cell.Style.Font.FontColor = XLColor.FromHtml(text);
        cell.Style.Font.Bold = true;
        cell.Style.Fill.BackgroundColor = XLColor.FromHtml(fill);
    }

    private static void WriteTotals(IXLWorksheet sheet, ExportTable table, int firstData, int lastData)
    {
        var row = lastData + 1;
        var range = sheet.Range(row, 1, row, table.Columns.Count);
        range.Style.Fill.BackgroundColor = TotalsFill;
        range.Style.Font.Bold = true;
        range.Style.Border.TopBorder = XLBorderStyleValues.Medium;
        range.Style.Border.TopBorderColor = Ink;
        sheet.Row(row).Height = 24;
        sheet.Cell(row, 1).Value = "المجموع (يتبع الفلتر)";

        for (var c = 0; c < table.Columns.Count; c++)
        {
            var column = table.Columns[c];
            if (!column.Total)
            {
                continue;
            }

            var letter = XLHelper.GetColumnLetterFromNumber(c + 1);
            var cell = sheet.Cell(row, c + 1);
            cell.FormulaA1 = $"SUBTOTAL(9,{letter}{firstData}:{letter}{lastData})";
            cell.Style.NumberFormat.Format = column.Type switch
            {
                ExportColumnType.Money => "#,##0.000",
                ExportColumnType.Number => "#,##0.###",
                _ => "#,##0",
            };
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }
    }

    /// <summary>Widths from the longest text of each column (header included), kept between 10 and 48 characters; no font is measured, so it works on any server.</summary>
    private static void FitWidths(IXLWorksheet sheet, ExportTable table)
    {
        for (var c = 0; c < table.Columns.Count; c++)
        {
            var column = table.Columns[c];
            var longest = column.Title.Length + 3;
            foreach (var row in table.Rows)
            {
                longest = Math.Max(longest, ShownLength(column.Type, row[c]));
            }

            var width = column.Type switch
            {
                ExportColumnType.Date => 13,
                ExportColumnType.DateTime => 18,
                _ => Math.Clamp(longest * 1.15 + 3, 10, 48),
            };
            if (column.Total)
            {
                width = Math.Max(width, 14);
            }

            sheet.Column(c + 1).Width = width;
        }
    }

    private static int ShownLength(ExportColumnType type, object? value) => value switch
    {
        null => 0,
        ExportStatus s => s.Label.Length + 4,
        ExportToned => 8,
        decimal d => type == ExportColumnType.Money ? d.ToString("#,##0.000", CultureInfo.InvariantCulture).Length : d.ToString("#,##0.###", CultureInfo.InvariantCulture).Length,
        string s => s.Length,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)?.Length ?? 0,
    };

    private static void SetupPrint(IXLWorksheet sheet, WorkbookInfo info)
    {
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.PagesWide = 1;
        sheet.PageSetup.PagesTall = 0;
        sheet.PageSetup.Margins.Left = sheet.PageSetup.Margins.Right = 0.4;
        sheet.PageSetup.SetRowsToRepeatAtTop(HeaderRow, HeaderRow);
        sheet.PageSetup.CenterHorizontally = true;
        sheet.PageSetup.Footer.Center.AddText(info.CompanyName, XLHFOccurrence.AllPages);
        sheet.PageSetup.Footer.Right.AddText("&P / &N", XLHFOccurrence.AllPages);
    }

    private static bool IsNumeric(ExportColumnType type) => type is ExportColumnType.Money or ExportColumnType.Number or ExportColumnType.Count or ExportColumnType.Percent;

    private static string SheetName(string title)
    {
        var cleaned = new string([.. title.Where(ch => !"[]:*?/\\".Contains(ch, StringComparison.Ordinal))]);
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }
}
