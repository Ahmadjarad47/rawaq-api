using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Stats;

/// <summary><see cref="IServiceTicketStats"/> (spec 19 section 2.5): two grouped queries, one over the door units installed in the period and one over the tickets created in it, merged per team.</summary>
internal sealed class ServiceTicketStats(IApplicationDbContext db) : IServiceTicketStats
{
    public async Task<IReadOnlyList<TeamServiceStats>> ForTeamsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var start = KuwaitDays.StartOf(from);
        var end = KuwaitDays.EndOf(to);

        var installed = await db.DoorUnits.AsNoTracking()
            .Where(u => u.InstalledByTeamId != null && u.InstalledOn >= from && u.InstalledOn <= to)
            .GroupBy(u => u.InstalledByTeamId!.Value)
            .Select(g => new { TeamId = g.Key, N = g.Count() })
            .ToListAsync(cancellationToken);

        var tickets = await (from t in db.ServiceTickets.AsNoTracking()
                             where t.Status != ServiceTicketStatus.Cancelled && t.CreatedAt >= start && t.CreatedAt < end && t.DoorUnitId != null
                             join u in db.DoorUnits.AsNoTracking() on t.DoorUnitId equals u.Id
                             where u.InstalledByTeamId != null
                             group t by u.InstalledByTeamId!.Value into g
                             select new { TeamId = g.Key, N = g.Count(), InWarranty = g.Count(x => x.InWarranty) })
            .ToListAsync(cancellationToken);

        var teams = installed.Select(i => i.TeamId).Union(tickets.Select(t => t.TeamId)).Distinct().ToList();
        return
        [
            .. teams.Select(id => new TeamServiceStats(
                id,
                installed.FirstOrDefault(i => i.TeamId == id)?.N ?? 0,
                tickets.FirstOrDefault(t => t.TeamId == id)?.N ?? 0,
                tickets.FirstOrDefault(t => t.TeamId == id)?.InWarranty ?? 0)).OrderBy(s => s.TeamId),
        ];
    }
}
