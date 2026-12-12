using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>Source <c>reviews</c> for an order delete (spec 25 section 2.3): the review of the order (index <c>ux_reviews_order</c>).</summary>
internal sealed class ReviewsPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "reviews";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Reviews.CountAsync(r => r.OrderId == id, cancellationToken);
    }
}
