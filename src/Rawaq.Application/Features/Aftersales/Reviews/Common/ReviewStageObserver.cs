using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>
/// R1 and R2 (spec 25): when an order reaches the Installed stage, by any road, one pending review is prepared for it (idempotent on the order: a second pass through stage 5 adds nothing). The install day and team follow
/// spec 19 R2; the city and the main family are snapshots for the public site. With a delay of 0 days (and the requests switched on) the request message is queued right here; otherwise the daily task does it later.
/// It only adds entities: the stage service's caller saves them with the stage change.
/// </summary>
internal sealed class ReviewStageObserver(IApplicationDbContext db, IClock clock, ReviewRequestor requestor) : IOrderStageObserver
{
    public async Task OnStageChangedAsync(Order order, StageMove move, CancellationToken cancellationToken)
    {
        if (move.ToStage != OrderStages.Installed || move.FromStage == OrderStages.Installed)
        {
            return;
        }

        var orderId = order.Id;
        if (db.Reviews.Local.Any(r => r.OrderId == orderId) || await db.Reviews.AsNoTracking().AnyAsync(r => r.OrderId == orderId, cancellationToken))
        {
            return;
        }

        var (installedOn, teamId) = await ReviewInstallation.LastJobAsync(db, orderId, clock.Today, cancellationToken);
        var family = await ReviewInstallation.MainFamilyAsync(db, orderId, cancellationToken);
        var customerId = order.CustomerId;
        var city = await db.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => c.City).FirstOrDefaultAsync(cancellationToken);
        var review = Review.Prepare(new ReviewDraft(orderId, teamId, installedOn, city, family));
        db.Reviews.Add(review);

        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.ReviewRequestsEnabled, s.ReviewRequestDelayDays, s.ReviewLinkValidDays }).FirstAsync(cancellationToken);
        if (settings.ReviewRequestsEnabled && settings.ReviewRequestDelayDays == 0)
        {
            await requestor.SendAsync(review, settings.ReviewLinkValidDays, cancellationToken);
        }
    }
}
