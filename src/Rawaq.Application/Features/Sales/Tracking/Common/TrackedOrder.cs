using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>What the tracking messages need of an order: its id, number, status, tracking token and customer.</summary>
internal sealed record TrackedOrder(Guid Id, string No, OrderStatus Status, string? Token, Guid CustomerId)
{
    public static TrackedOrder Of(Order order) => new(order.Id, order.No, order.Status, order.TrackingToken, order.CustomerId);
}
