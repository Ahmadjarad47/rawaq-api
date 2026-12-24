using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Public.Commands.SubmitPublicReview;

internal sealed class SubmitPublicReviewCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, INotifier notifier, IClock clock)
    : ICommandHandler<SubmitPublicReviewCommand, PublicReviewSubmitResponse>
{
    public async ValueTask<Result<PublicReviewSubmitResponse>> Handle(SubmitPublicReviewCommand command, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(command.Token))
        {
            return ReviewErrors.NotFound;
        }

        var token = command.Token;
        var found = await db.Reviews.AsNoTracking().Where(r => r.PublicToken == token).Select(r => r.Id).FirstOrDefaultAsync(cancellationToken);
        if (found == Guid.Empty)
        {
            return ReviewErrors.NotFound;
        }

        // Two submits of one review (a double tap) run one after the other, so the second finds it submitted (R6).
        await locks.AcquireAsync("review:" + found, cancellationToken);
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == found, cancellationToken);
        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        var orderId = review.OrderId;
        var customer = await (from o in db.Orders.AsNoTracking()
                              where o.Id == orderId
                              join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                              select new { OrderNo = o.No, c.Name }).FirstAsync(cancellationToken);
        var submission = new ReviewSubmission(command.Rating ?? 0, command.Comment, command.DisplayName, command.ConsentPublish);
        if (review.Submit(submission, TrackingRules.FirstName(customer.Name) is { Length: > 0 } first ? first : "عميل", clock.UtcNow, clock.Today) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        if (review.Rating <= Review.LowRating)
        {
            await notifier.NotifyAsync(
                new NotificationDraft(
                    "reviews-low",
                    NotificationSeverity.Warn,
                    new LocalizedText("تقييم ضعيف بعد التركيب", "Low post-installation review"),
                    new LocalizedText($"الطلب {customer.OrderNo}: {review.Rating} من 5 — تواصل مع العميل", $"Order {customer.OrderNo}: {review.Rating} of 5 — get in touch with the customer"),
                    $"/admin/aftersales?tab=reviews&review={review.Id}",
                    Permissions.AftersalesView,
                    null,
                    "reviews",
                    review.Id,
                    $"review-low:{review.Id}"),
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var google = await db.AppSettings.AsNoTracking().Select(s => s.GoogleReviewUrl).FirstAsync(cancellationToken);
        return new PublicReviewSubmitResponse(google);
    }
}
