using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>
/// The numbers of the team performance report (spec 24 section 4), shared by the screen and the export: one grouped statement over the done jobs and one over the planned ones (each on its index), the
/// teams, the working days and the rates of the settings, then the tickets of part 19 and the reviews of part 25 through their contracts. Nothing here loops over jobs.
/// </summary>
internal sealed class TeamPerformanceLoader(IApplicationDbContext db, IRawSql sql, IServiceTicketStats serviceTickets, IReviewStats reviews)
{
    private const string DoneStatement = """
        SELECT team_id AS team_id, count(*) AS done,
               count(*) FILTER (WHERE (completed_at AT TIME ZONE 'Asia/Kuwait')::date <= first_job_date) AS on_time
        FROM operations.jobs
        WHERE status = 'done' AND completed_at >= {0} AND completed_at < {1}
        GROUP BY team_id
        """;

    private const string PlannedStatement = """
        SELECT team_id AS team_id, count(*) AS planned,
               count(*) FILTER (WHERE reschedule_count > 0) AS rescheduled,
               count(*) FILTER (WHERE fail_count > 0) AS failed,
               coalesce(sum(fail_count), 0) AS fail_events
        FROM operations.jobs
        WHERE first_job_date >= {0}::date AND first_job_date <= {1}::date
        GROUP BY team_id
        """;

    public async Task<TeamPerformanceResponse> LoadAsync(DateOnly from, DateOnly to, TeamKind? kind, bool commissionVisible, DateOnly today, CancellationToken cancellationToken)
    {
        var done = await DoneByTeamAsync(from, to, cancellationToken);
        var planned = (await sql.QueryAsync<TeamPlannedRow>(PlannedStatement, [from, to], cancellationToken)).ToDictionary(r => r.TeamId);

        var teams = db.Teams.AsNoTracking();
        if (kind is { } k)
        {
            teams = teams.Where(t => t.Kind == k);
        }

        var teamList = await teams.Include(t => t.Members).OrderBy(t => t.Kind).ThenBy(t => t.Name).ThenBy(t => t.Id).ToListAsync(cancellationToken);
        var settings = await db.AppSettings.AsNoTracking()
            .Select(s => new { s.WorkingDays, s.CommissionDeliveryPerJob, s.CommissionInstallationPerJob })
            .FirstOrDefaultAsync(cancellationToken);
        var calendar = settings is null ? WorkCalendar.Default : new WorkCalendar(settings.WorkingDays.Select(d => (int)d));
        var workDays = TeamPerformanceRules.WorkDays(from, to, today, calendar);

        var tickets = (await serviceTickets.ForTeamsAsync(from, to, cancellationToken)).ToDictionary(s => s.TeamId);
        var ratings = (await reviews.ForTeamsAsync(from, to, cancellationToken)).ToDictionary(r => r.TeamId);

        var rows = new List<TeamPerformanceRow>();
        foreach (var team in teamList)
        {
            done.TryGetValue(team.Id, out var d);
            planned.TryGetValue(team.Id, out var p);

            // R10: a stopped team shows only when it has jobs in the period; an active one always does.
            if (!team.Active && d is null && p is null)
            {
                continue;
            }

            var jobsDone = (int)(d?.Done ?? 0);
            var onTime = (int)(d?.OnTime ?? 0);
            var rate = team.Kind == TeamKind.Delivery ? settings?.CommissionDeliveryPerJob ?? 0m : settings?.CommissionInstallationPerJob ?? 0m;
            TeamTickets? teamTickets = null;
            if (team.Kind == TeamKind.Installation)
            {
                teamTickets = tickets.TryGetValue(team.Id, out var t) ? new TeamTickets(t.Tickets, t.InWarrantyTickets) : new TeamTickets(0, 0);
            }

            rows.Add(new TeamPerformanceRow(
                team.Id,
                team.Name,
                team.NameEn,
                team.Kind,
                team.Active,
                [.. team.Members.OrderBy(m => m.Position).Select(m => m.Name)],
                jobsDone,
                onTime,
                TeamPerformanceRules.OnTimePct(onTime, jobsDone),
                (int)(p?.Planned ?? 0),
                (int)(p?.Rescheduled ?? 0),
                (int)(p?.Failed ?? 0),
                (int)(p?.FailEvents ?? 0),
                TeamPerformanceRules.PerWorkDay(jobsDone, workDays),
                teamTickets,
                ratings.TryGetValue(team.Id, out var r) && r.Count > 0 ? new TeamRating(Math.Round(r.Average, 1, MidpointRounding.AwayFromZero), r.Count) : null,
                commissionVisible ? TeamPerformanceRules.Commission(rate, jobsDone) : null));
        }

        var totals = new TeamPerformanceTotals(
            Total(rows, workDays, commissionVisible),
            Total([.. rows.Where(r => r.Kind == TeamKind.Delivery)], workDays, commissionVisible),
            Total([.. rows.Where(r => r.Kind == TeamKind.Installation)], workDays, commissionVisible));
        return new TeamPerformanceResponse(from, to, workDays, commissionVisible, rows, totals);
    }

    /// <summary>
    /// R3, R4: the done jobs and the on-time ones of every team that finished a job in <paramref name="from"/>..<paramref name="to"/> (Kuwait days), one grouped statement. The report uses it, and so does the
    /// calendar of part 16 for the on-time share on its team lanes (the same numbers as the report for the same period).
    /// </summary>
    public async Task<Dictionary<Guid, TeamDoneRow>> DoneByTeamAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        (await sql.QueryAsync<TeamDoneRow>(DoneStatement, [KuwaitDays.StartOf(from), KuwaitDays.EndOf(to)], cancellationToken)).ToDictionary(r => r.TeamId);

    private static TeamPerformanceTotal Total(IReadOnlyList<TeamPerformanceRow> rows, int workDays, bool commissionVisible)
    {
        var done = rows.Sum(r => r.JobsDone);
        var onTime = rows.Sum(r => r.OnTime);
        var withTickets = rows.Where(r => r.Tickets is not null).ToList();
        var rating = TeamPerformanceRules.WeightedRating(rows.Where(r => r.Rating is not null).Select(r => (r.Rating!.Avg, r.Rating.Count)));
        return new TeamPerformanceTotal(
            done,
            onTime,
            TeamPerformanceRules.OnTimePct(onTime, done),
            rows.Sum(r => r.Planned),
            rows.Sum(r => r.Rescheduled),
            rows.Sum(r => r.Failed),
            rows.Sum(r => r.FailEvents),
            TeamPerformanceRules.PerWorkDay(done, workDays),
            withTickets.Count == 0 ? null : new TeamTickets(withTickets.Sum(r => r.Tickets!.Total), withTickets.Sum(r => r.Tickets!.InWarranty)),
            rating is null ? null : new TeamRating(rating.Value, rows.Where(r => r.Rating is not null).Sum(r => r.Rating!.Count)),
            commissionVisible ? rows.Sum(r => r.Commission ?? 0m) : null);
    }
}
