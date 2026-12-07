// The Like and ToLower calls are translated to SQL, not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311, CA1862
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrders;

internal sealed class GetPurchaseOrdersQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetPurchaseOrdersQuery, PagedList<PoListItem>>
{
    public async ValueTask<Result<PagedList<PoListItem>>> Handle(GetPurchaseOrdersQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        if (SearchPattern.IsUsable(query.Q))
        {
            return await LoadAsync(query, request, cancellationToken);
        }

        var key = CacheKeys.For("inventory", "purchase-orders:list", ("status", query.Status), ("supplier", query.Supplier), ("page", request.Page), ("size", request.Take));
        return await cache.GetOrSetAsync(key, token => LoadAsync(query, request, token), ["purchase-orders"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private async Task<PagedList<PoListItem>> LoadAsync(GetPurchaseOrdersQuery query, PageRequest request, CancellationToken cancellationToken)
    {
        var orders = db.PurchaseOrders.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Status))
        {
            var status = Enum.GetValues<PurchaseOrderStatus>().Single(s => JsonNamingPolicy.KebabCaseLower.ConvertName(s.ToString()) == query.Status);
            orders = orders.Where(p => p.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Supplier))
        {
            var supplier = query.Supplier.Trim().ToLower();
            orders = orders.Where(p => p.Supplier.ToLower() == supplier);
        }

        if (SearchPattern.IsUsable(query.Q))
        {
            var pattern = SearchPattern.Contains(query.Q!.Trim().ToLowerInvariant());
            orders = orders.Where(p => EF.Functions.Like((p.No + " " + p.Supplier).ToLower(), pattern, SearchPattern.EscapeCharacter));
        }

        var total = await orders.CountAsync(cancellationToken);
        var page = await orders.OrderByDescending(p => p.PoDate).ThenByDescending(p => p.No).Skip(request.Skip).Take(request.Take).ToListAsync(cancellationToken);

        var ids = page.Select(p => p.Id).ToList();
        var counts = await db.Set<PoLine>().AsNoTracking().Where(l => ids.Contains(l.PoId)).GroupBy(l => l.PoId).Select(g => new { Id = g.Key, N = g.Count() })
            .ToDictionaryAsync(g => g.Id, g => g.N, cancellationToken);
        var items = page.Select(p => new PoListItem(p.Id, p.No, p.Supplier, p.PoDate, p.ExpectedDate, p.Status, p.Total, counts.GetValueOrDefault(p.Id), p.Version)).ToList();
        return new PagedList<PoListItem>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}
