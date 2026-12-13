using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>Reads one service ticket as the admin sees it (no tracking, so it also sees what the caller just saved in the same transaction).</summary>
internal static class ServiceTicketReader
{
    public static async Task<ServiceTicketResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken)
    {
        var row = await (from t in db.ServiceTickets.AsNoTracking()
                         where t.Id == id
                         join o in db.Orders.AsNoTracking() on t.OrderId equals o.Id
                         join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                         select new { Ticket = t, OrderNo = o.No, o.CustomerId, CustomerName = c.Name }).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var t2 = row.Ticket;
        var doorCode = t2.DoorUnitId is { } unitId
            ? await db.DoorUnits.AsNoTracking().Where(u => u.Id == unitId).Select(u => u.Code).FirstOrDefaultAsync(cancellationToken)
            : null;
        var teamName = t2.TeamId is { } teamId
            ? await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => t.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        return new ServiceTicketResponse(
            t2.Id, t2.No, t2.Status, t2.Source, t2.OrderId, row.OrderNo, row.CustomerId, row.CustomerName, t2.DoorUnitId, doorCode, t2.ContactName, t2.ContactPhone, t2.Description,
            t2.VisitDate, t2.VisitWindow, t2.TeamId, teamName, t2.InWarranty, t2.ChargeAmount, t2.ResolutionNote, t2.StaffNote, t2.DoneAt, t2.ClosedAt, t2.CreatedAt, t2.Version);
    }
}
