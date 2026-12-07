using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrderById;

internal sealed class GetOrderByIdQueryHandler(IApplicationDbContext db, ICacheService cache, IClock clock) : IQueryHandler<GetOrderByIdQuery, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(GetOrderByIdQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var key = CacheKeys.For("sales", "orders", ("id", query.Id), ("today", today));

        // A missing order is not stored (the factory answers null with Store = false).
        var found = await cache.GetOrSetConditionalAsync(
            key,
            async token =>
            {
                var order = await OrderReader.LoadAsync(db, query.Id, today, token);
                return new CacheResult<OrderResponse?>(order, order is not null);
            },
            ["orders", "orders:" + query.Id, "customers"],
            TimeSpan.FromMinutes(10),
            cancellationToken);
        return found is null ? OrderErrors.NotFound : found;
    }
}
