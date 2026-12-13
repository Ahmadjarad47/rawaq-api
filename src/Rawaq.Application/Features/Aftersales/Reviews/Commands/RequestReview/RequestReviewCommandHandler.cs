using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Commands.RequestReview;

internal sealed class RequestReviewCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, ReviewRequestor requestor, IPublicSiteLinks links, IClock clock)
    : ICommandHandler<RequestReviewCommand, RequestReviewResponse>
{
    public async ValueTask<Result<RequestReviewResponse>> Handle(RequestReviewCommand command, CancellationToken cancellationToken)
    {
        var orderId = command.OrderId;
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new { o.Status, o.Stage, o.CustomerId }).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (order.Status == OrderStatus.Cancelled || order.Stage != OrderStages.Installed)
        {
            return ReviewErrors.OrderNotInstalled;
        }

        // Two requests for one order (a double click) run one after the other, so the second sees the first.
        await locks.AcquireAsync("review-order:" + orderId, cancellationToken);
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.OrderId == orderId, cancellationToken);
        if (review is null)
        {
            var (installedOn, teamId) = await ReviewInstallation.LastJobAsync(db, orderId, clock.Today, cancellationToken);
            var family = await ReviewInstallation.MainFamilyAsync(db, orderId, cancellationToken);
            var customerId = order.CustomerId;
            var city = await db.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => c.City).FirstOrDefaultAsync(cancellationToken);
            review = Review.Prepare(new ReviewDraft(orderId, teamId, installedOn, city, family));
            db.Reviews.Add(review);
        }

        if (review.IsSubmitted)
        {
            return ReviewErrors.AlreadySubmitted;
        }

        if (!review.CanRequestAgain)
        {
            return ReviewErrors.TooManyRequests;
        }

        var validDays = await db.AppSettings.AsNoTracking().Select(s => (int)s.ReviewLinkValidDays).FirstAsync(cancellationToken);
        var outcome = await requestor.SendAsync(review, validDays, cancellationToken);
        if (outcome is not (QueueOutcome.Queued or QueueOutcome.Duplicate))
        {
            return ReviewErrors.NoRecipient;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RequestReviewResponse(review.Id, review.Status, review.RequestCount, links.Review(review.PublicToken));
    }
}
