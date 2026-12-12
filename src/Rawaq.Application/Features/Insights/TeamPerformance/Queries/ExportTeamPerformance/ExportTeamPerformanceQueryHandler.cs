using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.ExportTeamPerformance;

internal sealed class ExportTeamPerformanceQueryHandler(
    TeamPerformanceLoader loader,
    IApplicationDbContext db,
    IUserContext user,
    IClock clock,
    IWorkbookWriter workbook) : IQueryHandler<ExportTeamPerformanceQuery, ExportFile>
{
    private const int MaxJobs = 10_000;

    public async ValueTask<Result<ExportFile>> Handle(ExportTeamPerformanceQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        if (!TeamPerformanceRules.IsRangeValid(query.From, query.To))
        {
            return TeamPerformanceErrors.RangeInvalid;
        }

        var kind = TeamPerformanceKinds.Parse(query.Kind);
        var report = await loader.LoadAsync(query.From, query.To, kind, query.CommissionVisible, query.Today, cancellationToken);
        var baseName = $"team-performance-{query.From:yyyy-MM-dd}-{query.To:yyyy-MM-dd}";
        if (format.Value == ExportFormat.Csv)
        {
            return new ExportFile(baseName + ".csv", ExportFormats.CsvContentType, CsvBuilder.Build(CsvTable(report, kind)));
        }

        var jobs = await TeamJobsQuery.Build(db, query.From, query.To, null, kind).Take(MaxJobs).ToListAsync(cancellationToken);
        var teams = report.Teams.Select(t => new TeamPerformanceSheetTeam(
            t.Name, t.Kind, t.Active, string.Join("، ", t.Members), t.JobsDone, t.OnTime, t.OnTimePct, t.Failed, t.Rescheduled, t.PerWorkDay, t.Tickets?.Total, t.Tickets?.InWarranty, t.Rating?.Avg, t.Commission)).ToList();
        var sheetJobs = jobs.Select(TeamJobsQuery.WithOnTime).Select(j => new TeamPerformanceSheetJob(
            j.OrderNo, j.CustomerName, j.TeamName, j.FirstJobDate, j.JobDate, j.CompletedAt, j.Status, j.OnTime, j.RescheduleCount, j.FailCount)).ToList();
        var document = new TeamPerformanceDocument(query.From, query.To, report.WorkDays, kind is null ? null : kind == TeamKind.Delivery ? "توصيل" : "تركيب", report.CommissionVisible, teams, sheetJobs);

        var company = await db.AppSettings.AsNoTracking().Select(s => s.CompanyNameAr).FirstOrDefaultAsync(cancellationToken) ?? CompanyInfo.Defaults.NameAr;
        var info = new WorkbookInfo(company, user.UserName ?? string.Empty, clock.UtcNow);
        return new ExportFile(baseName + ".xlsx", ExportFormats.XlsxContentType, workbook.WriteTeamPerformance(document, info));
    }

    private static ExportTable CsvTable(TeamPerformanceResponse report, TeamKind? kind)
    {
        List<ExportColumn> columns =
        [
            new("team", "الفريق", ExportColumnType.Text),
            new("kind", "النوع", ExportColumnType.Text),
            new("members", "الأعضاء", ExportColumnType.Text),
            new("jobsDone", "المنجزة", ExportColumnType.Count, Total: true),
            new("onTime", "بالموعد", ExportColumnType.Count, Total: true),
            new("onTimePct", "نسبة الالتزام", ExportColumnType.Percent),
            new("planned", "المخطّطة", ExportColumnType.Count, Total: true),
            new("failed", "فشل", ExportColumnType.Count, Total: true),
            new("rescheduled", "تأجيل", ExportColumnType.Count, Total: true),
            new("perWorkDay", "معدّل/يوم", ExportColumnType.Number),
            new("tickets", "التذاكر", ExportColumnType.Count, Total: true),
            new("inWarranty", "منها بالضمان", ExportColumnType.Count, Total: true),
            new("rating", "التقييم", ExportColumnType.Number),
        ];
        if (report.CommissionVisible)
        {
            columns.Add(new ExportColumn("commission", "العمولة", ExportColumnType.Money, Total: true));
        }

        var rows = report.Teams.Select(t =>
        {
            List<object?> cells =
            [
                t.Name, t.Kind == TeamKind.Delivery ? "delivery" : "installation", string.Join("، ", t.Members), t.JobsDone, t.OnTime, t.OnTimePct, t.Planned, t.Failed, t.Rescheduled,
                t.PerWorkDay, t.Tickets?.Total, t.Tickets?.InWarranty, t.Rating?.Avg,
            ];
            if (report.CommissionVisible)
            {
                cells.Add(t.Commission);
            }

            return (IReadOnlyList<object?>)cells;
        }).ToList();

        var filters = ExportFilters.Describe(
            ("الفترة", $"{report.From:yyyy-MM-dd} - {report.To:yyyy-MM-dd}"),
            ("النوع", kind?.ToString().ToLowerInvariant()),
            ("أيام العمل", report.WorkDays.ToString(CultureInfo.InvariantCulture)));
        return new ExportTable("أداء الفرق", filters, columns, rows);
    }
}
