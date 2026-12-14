using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>Reads one door unit as the admin sees it (no tracking, so it also sees what the caller just saved in the same transaction).</summary>
internal static class DoorUnitReader
{
    private const int RecentTickets = 10;

    public static async Task<DoorUnitResponse?> LoadAsync(IApplicationDbContext db, IPublicSiteLinks links, IClock clock, Guid id, CancellationToken cancellationToken)
    {
        var row = await (from u in db.DoorUnits.AsNoTracking()
                         where u.Id == id
                         join o in db.Orders.AsNoTracking() on u.OrderId equals o.Id
                         join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                         select new { Unit = u, OrderNo = o.No, o.CustomerId, CustomerName = c.Name, CustomerPhone = c.Phone }).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var u2 = row.Unit;
        var teamName = u2.InstalledByTeamId is { } teamId
            ? await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => t.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var tickets = await db.ServiceTickets.AsNoTracking().Where(t => t.DoorUnitId == id).OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).Take(RecentTickets)
            .Select(t => new DoorUnitTicketRef(t.Id, t.No, t.Status, t.InWarranty, t.CreatedAt)).ToListAsync(cancellationToken);
        var today = clock.Today;

        return new DoorUnitResponse(
            u2.Id, u2.Code, u2.OrderId, row.OrderNo, row.CustomerId, row.CustomerName, row.CustomerPhone, u2.LineNo, u2.UnitNo, u2.ProductId, u2.ProductNameAr, u2.ProductNameEn,
            u2.Family, u2.Color, u2.Width, u2.Height, u2.InstalledOn, u2.InstalledByTeamId, teamName, u2.WarrantyMonths, u2.WarrantyEndsOn, u2.WarrantyActive(today),
            u2.WarrantyDaysLeft(today), u2.NextMaintenanceOn, u2.MaintenanceCycles, u2.Active, u2.InactiveReason, u2.InactiveSince, links.Door(u2.PublicToken), tickets, u2.Version);
    }
}
