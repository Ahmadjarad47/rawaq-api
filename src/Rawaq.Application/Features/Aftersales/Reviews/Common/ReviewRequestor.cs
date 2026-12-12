using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>
/// R2 and R12 (spec 25): queues the request message of a review through <see cref="ICustomerMessenger"/> (key <c>review:{orderId}:{n}</c>, so a repeat adds nothing) and, when the message exists, marks the review
/// requested (count, time, last day of the link). It only adds entities: the caller saves. A customer with no usable phone, or a template that is off, leaves the review as it is.
/// </summary>
internal sealed class ReviewRequestor(IApplicationDbContext db, ICustomerMessenger messenger, IPublicSiteLinks links, IClock clock)
{
    public async Task<QueueOutcome> SendAsync(Review review, int linkValidDays, CancellationToken cancellationToken)
    {
        var orderId = review.OrderId;
        var customer = await (from o in db.Orders.AsNoTracking()
                              where o.Id == orderId
                              join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                              select new { c.Id, c.Name, c.Phone, c.Email }).FirstAsync(cancellationToken);
        var number = review.RequestCount + 1;
        var result = await messenger.QueueAsync(
            new CustomerMessageDraft(
                ReviewTemplates.Request,
                new MessageRecipient(customer.Name, customer.Phone, customer.Email, customer.Id),
                new Dictionary<string, string> { ["customerName"] = customer.Name, ["link"] = links.Review(review.PublicToken) },
                SubjectType: "orders",
                SubjectId: orderId,
                DedupeKey: string.Create(CultureInfo.InvariantCulture, $"review:{orderId}:{number}")),
            cancellationToken);

        if (result.Outcome is QueueOutcome.Queued or QueueOutcome.Duplicate)
        {
            review.MarkRequested(clock.UtcNow, clock.Today, linkValidDays);
        }

        return result.Outcome;
    }
}
