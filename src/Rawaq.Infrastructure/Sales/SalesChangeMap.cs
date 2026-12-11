using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Sales;

/// <summary>
/// Parts 05, 06 and 20 topics and tags (spec 05, 06 and 20 section 5.1). A quote gives quotes and quotes:{id} (the SSE topic needs quotes.view);
/// its lines never change after creation, so only the root is mapped. An order gives orders and orders:{id} plus customers,
/// customers:{customerId} (the customer statistics), reports and eta, and projects and projects:{projectId} when it belongs to a project; its lines and
/// payments are child rows that touch the root (Order.Touch), so they are not mapped and one updated event goes out for the root. A contract project gives
/// projects, projects:{id}, customers:{customerId} and orders (its totals come from its orders); the handlers that change an order of a project touch the
/// project too, so its event goes out. The contractor terms give contractor-pricing and contractor-pricing:{customerId} (the price rows touch the terms).
/// </summary>
public sealed class SalesChangeMap : ChangeMap
{
    public SalesChangeMap()
    {
        Map<Quote>("quotes", e => e.Id);
        Map<Order>("orders", e => e.Id, o => ["customers", "customers:" + o.CustomerId, "reports", "eta", .. (o.ProjectId is { } p ? new[] { "projects", "projects:" + p } : [])]);
        Map<ContractProject>("projects", e => e.Id, p => ["customers:" + p.CustomerId, "orders"]);
        Map<ContractorTerms>("contractor-pricing", e => e.Id, t => ["customers:" + t.Id]);
    }
}
