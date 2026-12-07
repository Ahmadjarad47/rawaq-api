using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrderCounts;

/// <summary>
/// The tab counters and the active orders per stage (one <c>count(*) FILTER</c> query, no filters). Cached 2 minutes (tag <c>orders</c>); the key has today
/// because <c>overdue</c> changes at midnight with no write.
/// </summary>
public sealed record GetOrderCountsQuery : IQuery<OrderCountsResponse>;
