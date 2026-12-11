using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Infrastructure.Aftersales;

/// <summary>
/// Part 19 topics and tags (spec 19 section 2.6). A door unit gives <c>door-units</c>, <c>door-units:{id}</c> and <c>orders:{orderId}</c> (the order page shows a summary of its doors); a service ticket gives
/// <c>service-tickets</c>, <c>service-tickets:{id}</c> and <c>door-units:{doorUnitId}</c> (the door detail lists its tickets). The public door page is never cached.
/// </summary>
public sealed class AftersalesChangeMap : ChangeMap
{
    public AftersalesChangeMap()
    {
        Map<DoorUnit>("door-units", e => e.Id, u => ["orders:" + u.OrderId]);
        Map<ServiceTicket>("service-tickets", e => e.Id, t => t.DoorUnitId is { } unit ? ["door-units:" + unit, "orders:" + t.OrderId] : ["orders:" + t.OrderId]);
    }
}
