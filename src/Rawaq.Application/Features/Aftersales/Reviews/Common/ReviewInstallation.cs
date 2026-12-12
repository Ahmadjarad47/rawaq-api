using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>R1 (spec 25): the same rule as spec 19 R2 for the install day and the team (the last done installation job, also one done in this very transaction), and the family most of the order is made of.</summary>
internal static class ReviewInstallation
{
    public static async Task<(DateOnly InstalledOn, Guid? TeamId)> LastJobAsync(IApplicationDbContext db, Guid orderId, DateOnly today, CancellationToken cancellationToken)
    {
        var saved = await db.Jobs.AsNoTracking()
            .Where(j => j.OrderId == orderId && j.Kind == TeamKind.Installation && j.Status == JobStatus.Done && j.CompletedAt != null)
            .Select(j => new { j.TeamId, At = j.CompletedAt!.Value }).ToListAsync(cancellationToken);
        var inFlight = db.Jobs.Local.Where(j => j.OrderId == orderId && j.Kind == TeamKind.Installation && j.Status == JobStatus.Done && j.CompletedAt != null)
            .Select(j => new { j.TeamId, At = j.CompletedAt!.Value });
        var last = saved.Concat(inFlight).OrderByDescending(j => j.At).FirstOrDefault();
        return last is null ? (today, null) : (KuwaitTime.DayOf(last.At), last.TeamId);
    }

    /// <summary>The family with the most doors in the order (ties go to the first by name), or null for an order without lines.</summary>
    public static async Task<string?> MainFamilyAsync(IApplicationDbContext db, Guid orderId, CancellationToken cancellationToken)
    {
        var rows = await (from i in db.Set<Rawaq.Domain.Sales.OrderItem>().AsNoTracking()
                          where i.OrderId == orderId
                          join p in db.Products.AsNoTracking() on i.ProductId equals p.Id
                          select new { p.Family, i.Qty }).ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.Family).OrderByDescending(g => g.Sum(r => r.Qty)).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();
    }
}
