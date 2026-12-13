using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Queries.GetOrderTracking;

/// <summary>Part 27: the tracking link of an order and the tracking messages queued for it (<c>orders.view</c>). An unknown order is <c>Order.NotFound</c>. Not cached (the link is a secret and changes rarely).</summary>
public sealed record GetOrderTrackingQuery(Guid OrderId) : IQuery<OrderTrackingResponse>;
