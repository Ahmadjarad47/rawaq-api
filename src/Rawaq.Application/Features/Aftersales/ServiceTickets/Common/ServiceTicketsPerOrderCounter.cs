using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>Source <c>service-tickets</c> for an order delete (spec 19 section 2.5): the service tickets of the order (index <c>ix_service_tickets_order</c>).</summary>
internal sealed class ServiceTicketsPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "service-tickets";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.ServiceTickets.CountAsync(t => t.OrderId == id, cancellationToken);
    }
}
