using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;

/// <summary>
/// A page of orders (spec 06 section 5). Cached 5 minutes (tags <c>orders</c> and <c>customers</c>, plus <c>products</c> with <c>include=items</c>); the key has today because <c>overdue</c> changes at midnight with no
/// write. The free-text filter <c>Q</c> is not cached (unbounded keys). <c>Include</c> is a comma list of <c>items</c> and <c>payments</c>: each adds one query for the whole page.
/// </summary>
public sealed record GetOrdersQuery(OrderFilter Filter, int Page, int PageSize, string? Include = null) : IQuery<PagedList<OrderListItem>>, IOrderFilterQuery;
