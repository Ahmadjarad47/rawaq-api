using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;

internal sealed class GetOrdersQueryHandler(IApplicationDbContext db, ICacheService cache, IClock clock)
    : IQueryHandler<GetOrdersQuery, PagedList<OrderListItem>>
{
    public async ValueTask<Result<PagedList<OrderListItem>>> Handle(GetOrdersQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;
        var today = clock.Today;
        var includes = OrderIncludes.Parse(query.Include) ?? OrderIncludes.None;

        Task<PagedList<OrderListItem>> Load(CancellationToken token) =>
            OrderQueries.PageAsync(db, OrderQueries.Rows(db, filter, today), request, today, includes, token);

        if (SearchPattern.IsUsable(filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "sales",
            "orders:list:" + today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            ("status", filter.Status),
            ("active", filter.Active),
            ("pay", filter.Pay),
            ("stage", filter.Stage),
            ("customer", filter.CustomerId),
            ("project", filter.ProjectId),
            ("due", filter.DueWithinDays),
            ("from", filter.From),
            ("to", filter.To),
            ("sort", filter.Sort),
            ("page", request.Page),
            ("size", request.Take),
            ("include", includes.Key));
        return await cache.GetOrSetAsync(key, Load, includes.Items ? ["orders", "customers", "products"] : ["orders", "customers"], TimeSpan.FromMinutes(5), cancellationToken);
    }
}
