using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Queries.GetPublicTracking;

internal sealed class GetPublicTrackingQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetPublicTrackingQuery, PublicTrackingResponse>
{
    /// <summary>R9: at most this many door pages are listed.</summary>
    public const int MaxDoors = 100;

    public async ValueTask<Result<PublicTrackingResponse>> Handle(GetPublicTrackingQuery query, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(query.Token))
        {
            return TrackingErrors.NotFound;
        }

        var token = query.Token;
        var order = await (from o in db.Orders.AsNoTracking()
                           where o.TrackingToken == token
                           join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                           select new { o.Id, o.No, o.Status, o.Stage, o.OrderDate, o.DueDate, o.Total, o.Paid, o.DoorCount, o.CreatedAt, o.UpdatedAt, CustomerName = c.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            // Quote tracking: a request sales has not turned into an order yet has its own page.
            var quotePage = await QuoteTrackingPage.FindAsync(db, token, cancellationToken);
            return quotePage is null ? TrackingErrors.NotFound : quotePage;
        }

        var orderId = order.Id;
        var cancelled = order.Status == OrderStatus.Cancelled;
        var today = clock.Today;

        var changes = await db.Set<OrderStageEvent>().AsNoTracking().Where(e => e.OrderId == orderId).OrderBy(e => e.At).ThenBy(e => e.Id)
            .Select(e => new { e.FromStage, e.ToStage, e.At }).ToListAsync(cancellationToken);
        var timeline = TrackingTimeline.Build(order.Stage, order.OrderDate, changes.Select(e => new StageCrossing(e.FromStage, e.ToStage, KuwaitTime.DayOf(e.At))));

        var lines = await (from i in db.Set<OrderItem>().AsNoTracking()
                           where i.OrderId == orderId
                           join p in db.Products.AsNoTracking() on i.ProductId equals p.Id
                           orderby i.LineNo
                           select new PublicTrackingLine(p.Id, p.Slug, p.Name, p.NameEn, p.Type, p.Family, i.Color, i.Width, i.Height, i.Qty)).ToListAsync(cancellationToken);

        PublicTrackingVisit? visit = null;
        if (!cancelled)
        {
            visit = await (from j in db.Jobs.AsNoTracking()
                           where j.OrderId == orderId && (j.Status == JobStatus.Planned || j.Status == JobStatus.OnTheWay)
                           join t in db.Teams.AsNoTracking() on j.TeamId equals t.Id
                           orderby j.JobDate, j.Window
                           select new PublicTrackingVisit(j.Kind, j.JobDate, j.Window, j.Status, t.Name, t.NameEn)).FirstOrDefaultAsync(cancellationToken);
        }

        var installed = !cancelled && order.Stage == OrderStages.Installed;
        IReadOnlyList<PublicTrackingDoor> doors = [];
        string? reviewToken = null;
        if (installed)
        {
            doors = await db.DoorUnits.AsNoTracking().Where(u => u.OrderId == orderId && u.Active).OrderBy(u => u.LineNo).ThenBy(u => u.UnitNo).Take(MaxDoors)
                .Select(u => new PublicTrackingDoor(u.PublicToken, u.Code, u.ProductNameAr, u.ProductNameEn)).ToListAsync(cancellationToken);
            reviewToken = await db.Reviews.AsNoTracking()
                .Where(r => r.OrderId == orderId && r.Status == ReviewStatus.Requested && (r.ExpiresOn == null || r.ExpiresOn >= today))
                .Select(r => r.PublicToken).FirstOrDefaultAsync(cancellationToken);
        }

        var settings = await db.AppSettings.AsNoTracking()
            .Select(s => new { s.CompanyNameAr, s.CompanyNameEn, s.ContactPhone, s.ContactWhatsapp, s.TrackingShowBalance }).FirstAsync(cancellationToken);
        // A cancelled order asks for no money: the page must not show a remaining amount for doors nobody will make.
        var payment = settings.TrackingShowBalance && !cancelled ? new PublicTrackingPayment(OrderRules.PaymentState(order.Total, order.Paid), order.Total - order.Paid) : null;
        var state = cancelled ? PublicTrackingState.Cancelled : order.Status == OrderStatus.Completed ? PublicTrackingState.Completed : PublicTrackingState.Active;

        return new PublicTrackingResponse(
            order.No,
            TrackingRules.FirstName(order.CustomerName),
            state,
            order.Stage,
            OrderStages.Key(order.Stage),
            order.OrderDate,
            order.DueDate,
            timeline,
            visit,
            order.DoorCount,
            lines,
            payment,
            doors,
            reviewToken,
            new PublicTrackingCompany(settings.CompanyNameAr, settings.CompanyNameEn),
            new PublicDoorContact(settings.ContactPhone, settings.ContactWhatsapp),
            order.UpdatedAt ?? order.CreatedAt);
    }
}
