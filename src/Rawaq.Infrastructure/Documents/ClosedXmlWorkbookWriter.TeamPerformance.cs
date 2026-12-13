using System.Globalization;
using ClosedXML.Excel;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Common.Export;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The team performance workbook (spec 24 section 5), in the house style of the exports (right to left, a merged charcoal title, a gray subtitle with the period, the working days and who exported it, a frozen
/// linen header with an auto filter, print on one landscape page wide). Sheet one is the summary: a block per kind with a <c>SUBTOTAL</c> row, a grand total row, the on-time percentage as a number
/// (<c>0.0%</c>) colored green from 90, orange from 75 and red below, the rating as <c>0.0 ★</c>, the commission only for a user who may see it. Sheet two lists every job of the period.
/// </summary>
internal sealed partial class ClosedXmlWorkbookWriter
{
    private const string TeamsSheet = "الملخّص";
    private const string TeamJobsSheet = "المهمات";
    private const string PercentFormat = "0.0%";
    private const string RatingFormat = "0.0\" ★\"";
    private const string Dash = "—";

    public byte[] WriteTeamPerformance(TeamPerformanceDocument document, WorkbookInfo info)
    {
        using var workbook = new XLWorkbook();
        workbook.Properties.Title = "أداء الفرق";
        workbook.Properties.Author = info.CompanyName;
        workbook.Properties.Company = info.CompanyName;
        workbook.Properties.Subject = "أداء الفرق";
        workbook.Properties.Created = info.ExportedAt.UtcDateTime;

        WriteTeamsSheet(workbook.AddWorksheet(TeamsSheet), document, info);
        WriteTeamJobsSheet(workbook.AddWorksheet(TeamJobsSheet), document, info);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string TeamSubtitle(TeamPerformanceDocument document, WorkbookInfo info)
    {
        var exported = info.ExportedAt.ToOffset(KuwaitOffset).ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        var by = string.IsNullOrWhiteSpace(info.UserName) ? string.Empty : $" بواسطة {info.UserName}";
        var kind = document.KindLabel is { Length: > 0 } label ? $"   |   النوع: {label}" : string.Empty;
        return $"الفترة: {DocumentText.DateText(document.From)} - {DocumentText.DateText(document.To)}   |   أيام العمل: {document.WorkDays}{kind}   |   صدر {exported}{by}";
    }

    private static string KindName(TeamKind kind) => kind == TeamKind.Delivery ? "توصيل" : "تركيب";

    private static ExportTone PercentTone(decimal pct) => pct switch
    {
        >= 90m => ExportTone.Ok,
        >= 75m => ExportTone.Warn,
        _ => ExportTone.Bad,
    };

    private static void WriteTeamsSheet(IXLWorksheet sheet, TeamPerformanceDocument document, WorkbookInfo info)
    {
        StartSheet(sheet);
        var money = document.CommissionVisible;
        (string Title, bool Number)[] columns =
        [
            ("الفريق", false), ("النوع", false), ("الأعضاء", false), ("المنجزة", true), ("بالموعد", true), ("نسبة الالتزام", true), ("فشل", true), ("تأجيل", true),
            ("معدّل/يوم", true), ("التذاكر", true), ("منها بالضمان", true), ("التقييم", true),
            .. (money ? [("العمولة", true)] : Array.Empty<(string, bool)>()),
        ];
        TitleRows(sheet, columns.Length, $"{info.CompanyName} — أداء الفرق", TeamSubtitle(document, info));
        StatementHeader(sheet, 3, columns);

        var row = 4;
        var firstTeamRow = row;
        foreach (var kind in new[] { TeamKind.Delivery, TeamKind.Installation })
        {
            var teams = document.Teams.Where(t => t.Kind == kind).ToList();
            if (teams.Count == 0)
            {
                continue;
            }

            var first = row;
            for (var i = 0; i < teams.Count; i++)
            {
                WriteTeamRow(sheet, row, teams[i], money, zebra: i % 2 == 1);
                row++;
            }

            WriteTotalRow(sheet, row, $"إجمالي {KindName(kind)}", first, row - 1, teams, document.WorkDays, columns.Length, money, grand: false);
            row++;
        }

        if (document.Teams.Count > 0)
        {
            WriteTotalRow(sheet, row, "الإجمالي", firstTeamRow, row - 1, document.Teams, document.WorkDays, columns.Length, money, grand: true);
        }

        var widths = new double[] { 24, 10, 34, 11, 11, 14, 9, 9, 12, 11, 13, 12, 15 };
        for (var c = 0; c < columns.Length; c++)
        {
            sheet.Column(c + 1).Width = widths[c];
        }

        sheet.SheetView.FreezeRows(3);
        sheet.Range(3, 1, Math.Max(row, 3), columns.Length).SetAutoFilter();
        SetupPrint(sheet, info);
    }

    private static void WriteTeamRow(IXLWorksheet sheet, int row, TeamPerformanceSheetTeam team, bool money, bool zebra)
    {
        sheet.Cell(row, 1).Value = team.Active ? team.Name : $"{team.Name} (متوقف)";
        sheet.Cell(row, 2).Value = KindName(team.Kind);
        sheet.Cell(row, 3).Value = team.Members;
        sheet.Cell(row, 4).Value = team.JobsDone;
        sheet.Cell(row, 5).Value = team.OnTime;
        SetPercent(sheet.Cell(row, 6), team.OnTimePct);
        sheet.Cell(row, 7).Value = team.Failed;
        sheet.Cell(row, 8).Value = team.Rescheduled;
        SetNumberOrDash(sheet.Cell(row, 9), team.PerWorkDay, "0.00");
        SetNumberOrDash(sheet.Cell(row, 10), team.Tickets, "#,##0");
        SetNumberOrDash(sheet.Cell(row, 11), team.InWarrantyTickets, "#,##0");
        SetNumberOrDash(sheet.Cell(row, 12), team.Rating, RatingFormat);
        if (money)
        {
            sheet.Cell(row, 13).Value = team.Commission ?? 0m;
            sheet.Cell(row, 13).Style.NumberFormat.Format = MoneyFormat;
        }

        var columns = money ? 13 : 12;
        var range = sheet.Range(row, 1, row, columns);
        range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        range.Style.Border.BottomBorderColor = Soft;
        if (zebra)
        {
            range.Style.Fill.BackgroundColor = Zebra;
        }

        for (var c = 4; c <= columns; c++)
        {
            sheet.Cell(row, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }

        sheet.Cell(row, 3).Style.Alignment.WrapText = true;
        PaintPercent(sheet.Cell(row, 6), team.OnTimePct);
    }

    private static void WriteTotalRow(
        IXLWorksheet sheet,
        int row,
        string label,
        int first,
        int last,
        IReadOnlyList<TeamPerformanceSheetTeam> teams,
        int workDays,
        int columns,
        bool money,
        bool grand)
    {
        sheet.Cell(row, 1).Value = label;
        foreach (var column in money ? new[] { 4, 5, 7, 8, 10, 11, 13 } : [4, 5, 7, 8, 10, 11])
        {
            var letter = XLHelper.GetColumnLetterFromNumber(column);
            sheet.Cell(row, column).FormulaA1 = $"SUBTOTAL(9,{letter}{first}:{letter}{last})";
            sheet.Cell(row, column).Style.NumberFormat.Format = column == 13 ? MoneyFormat : "#,##0";
        }

        // The weighted percentage and the daily rate are formulas over the subtotals of the same row.
        sheet.Cell(row, 6).FormulaA1 = $"IF(D{row}=0,\"{Dash}\",E{row}/D{row})";
        sheet.Cell(row, 6).Style.NumberFormat.Format = PercentFormat;
        sheet.Cell(row, 9).FormulaA1 = workDays == 0 ? $"\"{Dash}\"" : $"D{row}/{workDays.ToString(CultureInfo.InvariantCulture)}";
        sheet.Cell(row, 9).Style.NumberFormat.Format = "0.00";
        sheet.Cell(row, 12).Value = Dash;


        var range = sheet.Range(row, 1, row, columns);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = grand ? TotalsFill : Soft;
        range.Style.Border.TopBorder = grand ? XLBorderStyleValues.Medium : XLBorderStyleValues.Thin;
        range.Style.Border.TopBorderColor = Ink;
        sheet.Row(row).Height = grand ? 26 : 22;
        for (var c = 4; c <= columns; c++)
        {
            sheet.Cell(row, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }

        // The grand total reads the whole block; SUBTOTAL ignores the subtotal rows inside it, so nothing is counted twice. The percentage is painted last so the row fill does not hide its tone.
        PaintPercent(sheet.Cell(row, 6), TeamPerformanceRules.OnTimePct(teams.Sum(t => t.OnTime), teams.Sum(t => t.JobsDone)));
    }

    private static void SetPercent(IXLCell cell, decimal? pct)
    {
        if (pct is { } value)
        {
            cell.Value = value / 100m;
            cell.Style.NumberFormat.Format = PercentFormat;
        }
        else
        {
            cell.Value = Dash;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
    }

    private static void SetNumberOrDash(IXLCell cell, decimal? value, string format)
    {
        if (value is { } v)
        {
            cell.Value = v;
            cell.Style.NumberFormat.Format = format;
        }
        else
        {
            cell.Value = Dash;
            cell.Style.Font.FontColor = Muted;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
    }

    private static void SetNumberOrDash(IXLCell cell, int? value, string format) => SetNumberOrDash(cell, (decimal?)value, format);

    /// <summary>Green from 90, orange from 75, red below (a bold number on a soft fill); a dash is left plain.</summary>
    private static void PaintPercent(IXLCell cell, decimal? pct)
    {
        if (pct is not { } value)
        {
            return;
        }

        StyleTone(cell, PercentTone(value));
    }

    private static void WriteTeamJobsSheet(IXLWorksheet sheet, TeamPerformanceDocument document, WorkbookInfo info)
    {
        StartSheet(sheet);
        (string Title, bool Number)[] columns =
        [
            ("رقم الطلب", false), ("العميل", false), ("الفريق", false), ("أول موعد", false), ("الموعد الحالي", false), ("تاريخ الإنجاز", false), ("الحالة", false), ("بالموعد", false), ("تأجيل", true), ("فشل", true),
        ];
        TitleRows(sheet, columns.Length, $"{info.CompanyName} — مهمات الفرق", TeamSubtitle(document, info));
        StatementHeader(sheet, 3, columns);

        var row = 4;
        foreach (var job in document.Jobs)
        {
            sheet.Cell(row, 1).Value = job.OrderNo;
            sheet.Cell(row, 2).Value = job.CustomerName;
            sheet.Cell(row, 3).Value = job.TeamName;
            sheet.Cell(row, 4).Value = job.FirstJobDate.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(row, 5).Value = job.JobDate.ToDateTime(TimeOnly.MinValue);
            if (job.CompletedAt is { } at)
            {
                sheet.Cell(row, 6).Value = at.ToOffset(KuwaitOffset).Date;
            }

            foreach (var date in new[] { 4, 5, 6 })
            {
                sheet.Cell(row, date).Style.NumberFormat.Format = "yyyy/mm/dd";
                sheet.Cell(row, date).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            }

            var (label, tone) = job.Status switch
            {
                JobStatus.Done => ("منجزة", ExportTone.Ok),
                JobStatus.Failed => ("فاشلة", ExportTone.Bad),
                JobStatus.OnTheWay => ("في الطريق", ExportTone.Info),
                _ => ("مخطّطة", ExportTone.Neutral),
            };
            sheet.Cell(row, 7).Value = label;
            StyleTone(sheet.Cell(row, 7), tone);
            sheet.Cell(row, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            var onTime = sheet.Cell(row, 8);
            if (job.OnTime is { } ok)
            {
                onTime.Value = ok ? "✓" : "✗";
                StyleTone(onTime, ok ? ExportTone.Ok : ExportTone.Bad);
            }
            else
            {
                onTime.Value = Dash;
                onTime.Style.Font.FontColor = Muted;
            }

            onTime.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Cell(row, 9).Value = job.RescheduleCount;
            sheet.Cell(row, 10).Value = job.FailCount;
            sheet.Cell(row, 9).Style.Alignment.Horizontal = sheet.Cell(row, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            var range = sheet.Range(row, 1, row, columns.Length);
            range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            range.Style.Border.BottomBorderColor = Soft;
            if ((row - 4) % 2 == 1)
            {
                foreach (var c in new[] { 1, 2, 3, 4, 5, 6, 9, 10 })
                {
                    sheet.Cell(row, c).Style.Fill.BackgroundColor = Zebra;
                }
            }

            row++;
        }

        var last = row - 1;
        if (document.Jobs.Count > 0)
        {
            sheet.Cell(row, 1).Value = "المجموع (يتبع الفلتر)";
            foreach (var column in new[] { 9, 10 })
            {
                var letter = XLHelper.GetColumnLetterFromNumber(column);
                sheet.Cell(row, column).FormulaA1 = $"SUBTOTAL(9,{letter}4:{letter}{last})";
                sheet.Cell(row, column).Style.NumberFormat.Format = "#,##0";
                sheet.Cell(row, column).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            }

            var totals = sheet.Range(row, 1, row, columns.Length);
            totals.Style.Fill.BackgroundColor = TotalsFill;
            totals.Style.Font.Bold = true;
            totals.Style.Border.TopBorder = XLBorderStyleValues.Medium;
            totals.Style.Border.TopBorderColor = Ink;
            sheet.Row(row).Height = 24;
        }

        var widths = new double[] { 14, 28, 22, 14, 14, 14, 12, 10, 9, 9 };
        for (var c = 0; c < columns.Length; c++)
        {
            sheet.Column(c + 1).Width = widths[c];
        }

        sheet.SheetView.FreezeRows(3);
        sheet.Range(3, 1, Math.Max(last, 3), columns.Length).SetAutoFilter();
        SetupPrint(sheet, info);
    }
}
