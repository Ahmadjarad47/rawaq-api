using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;

/// <summary>
/// A page of orders (spec 06 section 5). Cached 5 minutes (tags <c>orders</c> and <c>customers</c>); the key has today because <c>overdue</c> changes at midnight with no
/// write. The free-text filter <c>Q</c> is not cached (unbounded keys).
/// </summary>
public sealed record GetOrdersQuery(OrderFilter Filter, int Page, int PageSize) : IQuery<PagedList<OrderListItem>>, IOrderFilterQuery;
