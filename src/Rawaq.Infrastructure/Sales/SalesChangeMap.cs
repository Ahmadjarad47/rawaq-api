using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Sales;

/// <summary>
/// Parts 05 and 06 topics and tags (spec 05 and 06 section 5.1). A quote gives quotes and quotes:{id} (the SSE topic needs quotes.view);
/// its lines never change after creation, so only the root is mapped. An order gives orders and orders:{id} plus customers,
/// customers:{customerId} (the customer statistics), reports and eta; its lines and payments are child rows that touch the root
/// (Order.Touch), so they are not mapped and one updated event goes out for the root.
/// </summary>
public sealed class SalesChangeMap : ChangeMap
{
    public SalesChangeMap()
    {
        Map<Quote>("quotes", e => e.Id);
        Map<Order>("orders", e => e.Id, o => ["customers", "customers:" + o.CustomerId, "reports", "eta"]);
    }
}
