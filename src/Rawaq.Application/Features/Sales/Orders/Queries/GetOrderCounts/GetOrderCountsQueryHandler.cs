using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrderCounts;

internal sealed class GetOrderCountsQueryHandler(IApplicationDbContext db, ICacheService cache, IClock clock)
    : IQueryHandler<GetOrderCountsQuery, OrderCountsResponse>
{
    private static readonly OrderStatus[] Active = [OrderStatus.Pending, OrderStatus.InProgress];

    public async ValueTask<Result<OrderCountsResponse>> Handle(GetOrderCountsQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var key = CacheKeys.For("sales", "orders:counts", ("today", today));
        return await cache.GetOrSetAsync(key, token => LoadAsync(today, token), ["orders"], TimeSpan.FromMinutes(2), cancellationToken);
    }

    private async Task<OrderCountsResponse> LoadAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var row = await db.Orders.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                All = g.Count(),
                Pending = g.Count(o => o.Status == OrderStatus.Pending && o.DueDate >= today),
                InProgress = g.Count(o => o.Status == OrderStatus.InProgress && o.DueDate >= today),
                Completed = g.Count(o => o.Status == OrderStatus.Completed),
                Cancelled = g.Count(o => o.Status == OrderStatus.Cancelled),
                Overdue = g.Count(o => Active.Contains(o.Status) && o.DueDate < today),
                S0 = g.Count(o => Active.Contains(o.Status) && o.Stage == 0),
                S1 = g.Count(o => Active.Contains(o.Status) && o.Stage == 1),
                S2 = g.Count(o => Active.Contains(o.Status) && o.Stage == 2),
                S3 = g.Count(o => Active.Contains(o.Status) && o.Stage == 3),
                S4 = g.Count(o => Active.Contains(o.Status) && o.Stage == 4),
                S5 = g.Count(o => Active.Contains(o.Status) && o.Stage == 5),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? new OrderCountsResponse(0, 0, 0, 0, 0, 0, [0, 0, 0, 0, 0, 0])
            : new OrderCountsResponse(row.All, row.Pending, row.InProgress, row.Completed, row.Cancelled, row.Overdue, [row.S0, row.S1, row.S2, row.S3, row.S4, row.S5]);
    }
}
