using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;
using Rawaq.Application.Features.Operations.Calendar.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Calendar.Queries.GetCalendar;

internal sealed class GetCalendarQueryHandler(IApplicationDbContext db, TeamPerformanceLoader performance) : IQueryHandler<GetCalendarQuery, CalendarResponse>
{
    private const string Service = "service";

    public async ValueTask<Result<CalendarResponse>> Handle(GetCalendarQuery query, CancellationToken cancellationToken)
    {
        if (CalendarRules.Period(query.From, query.To, query.Today) is not { } period)
        {
            return CalendarErrors.RangeInvalid;
        }

        var (from, to) = period;
        var workingDays = await db.AppSettings.AsNoTracking().Select(s => s.WorkingDays).FirstOrDefaultAsync(cancellationToken);
        var holidays = await db.Holidays.AsNoTracking().Where(h => h.Day >= from && h.Day <= to).Select(h => new { h.Id, h.Day, h.Name, h.NameEn }).ToListAsync(cancellationToken);
        var calendar = new WorkCalendar(workingDays is null ? [0, 1, 2, 3, 4] : workingDays.Select(d => (int)d), holidays.Select(h => h.Day));
        var holidayOf = holidays.ToDictionary(h => h.Day, h => new CalendarHoliday(h.Id, h.Name, h.NameEn));
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays)
            .Select(d => new CalendarDay(d, JobRules.IsWeekend(d), !JobRules.IsWeekend(d) && calendar.IsWorkDay(d), holidayOf.GetValueOrDefault(d)))
            .ToList();

        // Every job and visit of the period (one team when asked): the load counts them all, whatever the kind and status filters show.
        var all = await LoadJobsAsync(from, to, query.TeamId, cancellationToken);
        if (query.VisitsVisible)
        {
            all.AddRange(await LoadVisitsAsync(from, to, query.TeamId, cancellationToken));
        }

        var entries = all.Where(e => Matches(e, query.Kind, query.Status))
            .OrderBy(e => e.Date).ThenBy(e => e.Window, StringComparer.Ordinal).ThenBy(e => e.OrderNo, StringComparer.Ordinal).ThenBy(e => e.Id)
            .ToList();

        var teams = await LoadLanesAsync(query, from, to, all, cancellationToken);
        var capacity = teams.ToDictionary(t => t.Id, t => t.Capacity);
        var load = all.Where(e => e.Type == "visit" || e.Status != "failed")
            .Where(e => capacity.ContainsKey(e.TeamId))
            .GroupBy(e => (e.TeamId, e.Date))
            .Select(g => new CalendarLoad(g.Key.TeamId, g.Key.Date, g.Count(), capacity[g.Key.TeamId], CalendarRules.IsOver(g.Count(), capacity[g.Key.TeamId])))
            .OrderBy(l => l.Date).ThenBy(l => l.TeamId)
            .ToList();

        return new CalendarResponse(from, to, query.Today, query.VisitsVisible, days, teams, entries, load);
    }

    /// <summary>R8: the kind and the status; a scheduled visit counts as planned, a done one as done, and no visit is on the way or failed.</summary>
    private static bool Matches(CalendarEntry entry, string? kind, string? status)
    {
        if (!string.IsNullOrEmpty(kind) && entry.Kind != kind)
        {
            return false;
        }

        if (string.IsNullOrEmpty(status))
        {
            return true;
        }

        return entry.Type == "job" ? entry.Status == status : (status, entry.Status) is ("planned", "scheduled") or ("done", "done");
    }

    private async Task<List<CalendarEntry>> LoadJobsAsync(DateOnly from, DateOnly to, Guid? teamId, CancellationToken cancellationToken)
    {
        var jobs = db.Jobs.AsNoTracking().Where(j => j.JobDate >= from && j.JobDate <= to);
        if (teamId is { } team)
        {
            jobs = jobs.Where(j => j.TeamId == team);
        }

        var rows = await (from j in jobs
                          join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          select new { j.Id, j.TeamId, j.JobDate, j.Window, j.Kind, j.Status, j.OrderId, o.No, c.Name, j.Address, o.DoorCount, j.Notes, j.Version })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new CalendarEntry(
            "job", r.Id, r.TeamId, r.JobDate, Text(r.Window), Text(r.Kind), Text(r.Status), r.OrderId, r.No, r.Name, r.Address, r.DoorCount, r.Notes, r.Version, null, null, null))];
    }

    /// <summary>R7: the service tickets with a team and a visit day in the period that are scheduled or done (spec 19); the address is the order site.</summary>
    private async Task<List<CalendarEntry>> LoadVisitsAsync(DateOnly from, DateOnly to, Guid? teamId, CancellationToken cancellationToken)
    {
        var tickets = db.ServiceTickets.AsNoTracking()
            .Where(t => t.TeamId != null && t.VisitDate != null && t.VisitDate >= from && t.VisitDate <= to
                && (t.Status == ServiceTicketStatus.Scheduled || t.Status == ServiceTicketStatus.Done));
        if (teamId is { } team)
        {
            tickets = tickets.Where(t => t.TeamId == team);
        }

        var rows = await (from t in tickets
                          join o in db.Orders.AsNoTracking() on t.OrderId equals o.Id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          join u in db.DoorUnits.AsNoTracking() on t.DoorUnitId equals (Guid?)u.Id into units
                          from u in units.DefaultIfEmpty()
                          select new
                          {
                              t.Id, TeamId = t.TeamId!.Value, VisitDate = t.VisitDate!.Value, t.VisitWindow, t.Status, t.OrderId, o.No, c.Name, o.Site, t.Description, t.Version,
                              TicketNo = t.No, DoorCode = u == null ? null : u.Code, t.InWarranty,
                          })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new CalendarEntry(
            "visit", r.Id, r.TeamId, r.VisitDate, Text(r.VisitWindow ?? JobWindow.Am), Service, Text(r.Status), r.OrderId, r.No, r.Name, r.Site, null, r.Description, r.Version,
            r.TicketNo, r.DoorCode, r.InWarranty))];
    }

    /// <summary>R9: the active teams of the asked kind (all of them for the visits) or the asked team, plus any stopped team that has something in the period; by kind then name.</summary>
    private async Task<List<CalendarTeam>> LoadLanesAsync(GetCalendarQuery query, DateOnly from, DateOnly to, List<CalendarEntry> all, CancellationToken cancellationToken)
    {
        var busy = all.Select(e => e.TeamId).Distinct().ToList();
        var teams = db.Teams.AsNoTracking();
        if (query.TeamId is { } teamId)
        {
            teams = teams.Where(t => t.Id == teamId);
        }
        else
        {
            TeamKind? kind = query.Kind switch
            {
                "delivery" => TeamKind.Delivery,
                "installation" => TeamKind.Installation,
                _ => null,
            };
            teams = kind is { } k ? teams.Where(t => t.Kind == k && (t.Active || busy.Contains(t.Id))) : teams.Where(t => t.Active || busy.Contains(t.Id));
        }

        var rows = await teams.Include(t => t.Members).OrderBy(t => t.Kind).ThenBy(t => t.Name).ThenBy(t => t.Id).ToListAsync(cancellationToken);

        // R18: the on-time share of each lane for the shown period, from the part 24 report's own statement (both need delivery.view, so whoever sees the calendar may see it).
        var done = await performance.DoneByTeamAsync(from, to, cancellationToken);
        return [.. rows.Select(t =>
        {
            var jobsDone = done.TryGetValue(t.Id, out var d) ? (int)d.Done : 0;
            var onTime = d is null ? 0 : (int)d.OnTime;
            return new CalendarTeam(t.Id, t.Name, t.NameEn, t.Kind, t.Active, t.DailyCapacity, [.. t.Members.OrderBy(m => m.Position).Select(m => m.Name)], jobsDone, onTime, TeamPerformanceRules.OnTimePct(onTime, jobsDone));
        })];
    }

    private static string Text<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());
}
