using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;

/// <summary>One purchase order with its lines (ETag, 404 when missing). Cached 5 minutes under <c>purchase-orders:{id}</c> and <c>stock</c> (the item names).</summary>
public sealed record GetPurchaseOrderByIdQuery(Guid Id) : ICachedQuery<PoResponse>
{
    public string CacheKey => CacheKeys.For("inventory", "purchase-orders", ("id", Id));

    public IReadOnlyCollection<string> Tags => [$"purchase-orders:{Id}", "stock"];

    public TimeSpan? Duration => null;
}
