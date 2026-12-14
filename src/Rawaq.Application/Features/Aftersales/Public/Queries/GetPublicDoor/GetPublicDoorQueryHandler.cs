using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicDoor;

internal sealed class GetPublicDoorQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetPublicDoorQuery, PublicDoorResponse>
{
    public async ValueTask<Result<PublicDoorResponse>> Handle(GetPublicDoorQuery query, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(query.Token))
        {
            return DoorUnitErrors.NotFound;
        }

        var token = query.Token;
        var row = await (from u in db.DoorUnits.AsNoTracking()
                         where u.PublicToken == token
                         join o in db.Orders.AsNoTracking() on u.OrderId equals o.Id
                         select new
                         {
                             u.Id,
                             u.Code,
                             u.ProductId,
                             u.ProductNameAr,
                             u.ProductNameEn,
                             u.Family,
                             u.Color,
                             u.Width,
                             u.Height,
                             u.InstalledOn,
                             u.WarrantyMonths,
                             u.WarrantyEndsOn,
                             u.NextMaintenanceOn,
                             u.Active,
                             Cancelled = o.Status == OrderStatus.Cancelled,
                         }).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return DoorUnitErrors.NotFound;
        }

        var slug = await db.Products.AsNoTracking().Where(p => p.Id == row.ProductId).Select(p => p.Slug).FirstOrDefaultAsync(cancellationToken);
        var unitId = row.Id;
        var ticket = await db.ServiceTickets.AsNoTracking()
            .Where(t => t.DoorUnitId == unitId && (t.Status == ServiceTicketStatus.Open || t.Status == ServiceTicketStatus.Scheduled))
            .Select(t => new PublicDoorTicket(t.No, t.Status, t.VisitDate, t.VisitWindow)).FirstOrDefaultAsync(cancellationToken);
        var contact = await db.AppSettings.AsNoTracking().Select(s => new PublicDoorContact(s.ContactPhone, s.ContactWhatsapp)).FirstAsync(cancellationToken);

        var today = clock.Today;
        return new PublicDoorResponse(
            row.Code,
            new PublicDoorProduct(row.ProductNameAr, row.ProductNameEn, row.Family, slug),
            row.Color,
            row.Width,
            row.Height,
            row.InstalledOn,
            new PublicDoorWarranty(row.WarrantyMonths, row.WarrantyEndsOn, today <= row.WarrantyEndsOn, Math.Max(0, row.WarrantyEndsOn.DayNumber - today.DayNumber)),
            row.Active ? row.NextMaintenanceOn : null,
            ticket,
            row.Active && !row.Cancelled,
            contact,
            row.Active);
    }
}
