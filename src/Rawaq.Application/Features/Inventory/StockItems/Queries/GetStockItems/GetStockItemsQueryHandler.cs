using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItems;

internal sealed class GetStockItemsQueryHandler(IApplicationDbContext db, ICacheService cache)
    : IQueryHandler<GetStockItemsQuery, PagedList<StockItemResponse>>
{
    public async ValueTask<Result<PagedList<StockItemResponse>>> Handle(GetStockItemsQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;

        async Task<PagedList<StockItemResponse>> Load(CancellationToken token)
        {
            var items = StockQueries.Items(db, filter);
            var total = await items.CountAsync(token);
            var page = await items.Skip(request.Skip).Take(request.Take).ToListAsync(token);
            return new PagedList<StockItemResponse>([.. page.Select(StockItemResponse.From)], Math.Max(request.Page, 1), request.Take, total);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "inventory",
            "stock:list",
            ("category", filter.Category),
            ("level", filter.Level),
            ("active", filter.Active),
            ("supplier", filter.Supplier),
            ("sort", filter.Sort),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["stock"], TimeSpan.FromMinutes(5), cancellationToken);
    }
}
