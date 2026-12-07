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

        Task<PagedList<CustomerListItem>> Load(CancellationToken token) => PagedList<CustomerListItem>.CreateAsync(
            CustomerQueries.Sorted(CustomerQueries.WithStats(CustomerQueries.Filtered(db, filter), stats), filter.Sort).ToItems(),
            request,
            token);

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
}
