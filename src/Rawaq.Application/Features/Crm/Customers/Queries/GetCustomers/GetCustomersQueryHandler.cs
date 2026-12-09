using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomers;

internal sealed class GetCustomersQueryHandler(IApplicationDbContext db, ICustomerOrderStats stats, ICacheService cache)
    : IQueryHandler<GetCustomersQuery, PagedList<CustomerListItem>>
{
    public async ValueTask<Result<PagedList<CustomerListItem>>> Handle(GetCustomersQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;

        Task<PagedList<CustomerListItem>> Load(CancellationToken token) => CustomerQueries.SortsByTotals(filter.Sort)
            ? PagedList<CustomerListItem>.CreateAsync(
                CustomerQueries.Sorted(CustomerQueries.WithStats(CustomerQueries.Filtered(db, filter), stats), filter.Sort).ToItems(),
                request,
                token)
            : LoadPageThenTotals(filter, request, token);

        if (SearchPattern.IsUsable(filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "crm",
            "customers:list",
            ("type", filter.Type?.Trim()),
            ("status", filter.Status),
            ("sort", filter.Sort),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["customers"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    /// <summary>
    /// Sorting by name or creation date does not need the totals to order the rows, so the page of customers is read first and the
    /// order totals are added for that page only: a <c>GROUP BY</c> limited to the page's ids (index on <c>customer_id</c>) instead of
    /// one over every order on each request. Same rows, order and numbers as the joined query.
    /// </summary>
    private async Task<PagedList<CustomerListItem>> LoadPageThenTotals(CustomerFilter filter, PageRequest request, CancellationToken token)
    {
        var customers = CustomerQueries.Filtered(db, filter);
        var total = await customers.CountAsync(token);
        var page = await CustomerQueries.SortedCustomers(customers, filter.Sort).Skip(request.Skip).Take(request.Take).ToListAsync(token);

        var ids = page.Select(c => c.Id).ToList();
        var totals = ids.Count == 0
            ? new Dictionary<Guid, CustomerOrderTotals>()
            : await stats.Totals().Where(t => ids.Contains(t.CustomerId)).ToDictionaryAsync(t => t.CustomerId, token);

        var items = page.Select(c =>
        {
            totals.TryGetValue(c.Id, out var t);
            var sum = t?.Total ?? 0m;
            var paid = t?.Paid ?? 0m;
            return new CustomerListItem(c.Id, c.Name, c.Type, c.Phone, c.Email, c.City, c.Status, c.CreatedAt, t?.Orders ?? 0, sum, paid, sum - paid, c.Version);
        }).ToList();

        return new PagedList<CustomerListItem>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}
