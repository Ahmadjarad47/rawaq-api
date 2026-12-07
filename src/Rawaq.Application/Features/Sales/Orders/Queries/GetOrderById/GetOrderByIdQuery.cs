using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrderById;

/// <summary>
/// One order with its lines, payments and quote (ETag). Cached 10 minutes (tags <c>orders</c>, <c>orders:{id}</c> and <c>customers</c>, because the customer's
/// name is in it); the key has today because the status key and the late days change at midnight with no write.
/// </summary>
public sealed record GetOrderByIdQuery(Guid Id) : IQuery<OrderResponse>;
