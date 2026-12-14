using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechAgenda;

internal sealed class GetTechAgendaQueryHandler(IApplicationDbContext db, TechScope scope, IPermissionResolver permissions, IClock clock)
    : IQueryHandler<GetTechAgendaQuery, AgendaResponse>
{
    public const int DaysBack = 7;
    public const int DaysAhead = 14;

    public async ValueTask<Result<AgendaResponse>> Handle(GetTechAgendaQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var (start, end) = (today.AddDays(-DaysBack), today.AddDays(DaysAhead));
        var teams = await scope.TeamsAsync(cancellationToken);
        if (teams.Count == 0)
        {
            return new AgendaResponse(today, start, end, [], [], []);
        }

        var teamNames = await db.Teams.AsNoTracking().Where(t => teams.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => (t.Name, t.NameEn), cancellationToken);
        var jobs = await (from j in db.Jobs.AsNoTracking()
                          where teams.Contains(j.TeamId) && j.JobDate >= start && j.JobDate <= end
                          join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          select new { j.Id, j.Kind, j.Status, j.JobDate, j.Window, j.TeamId, j.OrderId, o.No, c.Name, c.Phone, j.Address, o.DoorCount, j.Notes, j.Version })
            .ToListAsync(cancellationToken);
        var items = jobs.Select(j => new AgendaItem(
            "job", j.Id, Text(j.Kind), Text(j.Status), j.JobDate, Text(j.Window), j.TeamId, teamNames[j.TeamId].Name, teamNames[j.TeamId].NameEn, j.OrderId, j.No, null, null, j.Name,
            string.IsNullOrWhiteSpace(j.Phone) ? null : j.Phone, j.Address, j.DoorCount, j.Notes, j.Version)).ToList();

        if (await permissions.HasPermissionAsync(scope.UserId, Permissions.AftersalesView, cancellationToken))
        {
            var visits = await (from t in db.ServiceTickets.AsNoTracking()
                                where t.TeamId != null && teams.Contains(t.TeamId.Value) && t.VisitDate != null && t.VisitDate >= start && t.VisitDate <= end
                                    && (t.Status == ServiceTicketStatus.Scheduled || t.Status == ServiceTicketStatus.Done)
                                join o in db.Orders.AsNoTracking() on t.OrderId equals o.Id
                                join u in db.DoorUnits.AsNoTracking() on t.DoorUnitId equals (Guid?)u.Id into units
                                from u in units.DefaultIfEmpty()
                                select new
                                {
                                    t.Id, t.Status, VisitDate = t.VisitDate!.Value, t.VisitWindow, TeamId = t.TeamId!.Value, t.OrderId, o.No, TicketNo = t.No, DoorCode = u == null ? null : u.Code,
                                    t.ContactName, t.ContactPhone, o.Site, t.Description, t.Version,
                                })
                .ToListAsync(cancellationToken);
            items.AddRange(visits.Select(v => new AgendaItem(
                "visit", v.Id, "service", Text(v.Status), v.VisitDate, Text(v.VisitWindow ?? JobWindow.Am), v.TeamId, teamNames[v.TeamId].Name, teamNames[v.TeamId].NameEn, v.OrderId, v.No,
                v.TicketNo, v.DoorCode, v.ContactName, v.ContactPhone, v.Site, null, v.Description, v.Version)));
        }

        var ordered = items.OrderBy(i => i.Date).ThenBy(i => i.Window, StringComparer.Ordinal).ThenBy(i => i.OrderNo, StringComparer.Ordinal).ThenBy(i => i.Id).ToList();
        return new AgendaResponse(
            today,
            start,
            end,
            [.. ordered.Where(i => i.Date == today)],
            [.. ordered.Where(i => i.Date > today)],
            [.. ordered.Where(i => i.Date < today).OrderByDescending(i => i.Date).ThenBy(i => i.Window, StringComparer.Ordinal).ThenBy(i => i.OrderNo, StringComparer.Ordinal)]);
    }

    private static string Text<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());
}
