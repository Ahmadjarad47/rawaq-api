using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>The jobs of the period (done in it, by Kuwait day of completion, or first put on in it), newest day first, with the order number and the customer in one join.</summary>
internal static class TeamJobsQuery
{
    public static IQueryable<TeamJobItem> Build(IApplicationDbContext db, DateOnly from, DateOnly to, Guid? teamId, TeamKind? kind)
    {
        var start = KuwaitDays.StartOf(from);
        var end = KuwaitDays.EndOf(to);
        var jobs = db.Jobs.AsNoTracking()
            .Where(j => (j.Status == JobStatus.Done && j.CompletedAt >= start && j.CompletedAt < end) || (j.FirstJobDate >= from && j.FirstJobDate <= to));
        if (teamId is { } team)
        {
            jobs = jobs.Where(j => j.TeamId == team);
        }

        if (kind is { } k)
        {
            jobs = jobs.Where(j => j.Kind == k);
        }

        return from j in jobs
               join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
               join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
               join t in db.Teams.AsNoTracking() on j.TeamId equals t.Id
               orderby j.JobDate descending, j.Id
               select new TeamJobItem(j.Id, j.OrderId, o.No, c.Name, j.TeamId, t.Name, j.Kind, j.FirstJobDate, j.JobDate, j.CompletedAt, j.Status, null, j.RescheduleCount, j.FailCount);
    }

    /// <summary>R4: fills <c>OnTime</c> of a done job.</summary>
    public static TeamJobItem WithOnTime(TeamJobItem item) =>
        item.Status == JobStatus.Done && item.CompletedAt is { } at ? item with { OnTime = TeamPerformanceRules.IsOnTime(KuwaitDays.DateOf(at), item.FirstJobDate) } : item;
}
