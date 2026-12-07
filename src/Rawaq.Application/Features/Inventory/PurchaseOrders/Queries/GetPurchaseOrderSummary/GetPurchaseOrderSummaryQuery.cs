using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderSummary;

/// <summary>The purchase KPIs in one aggregate query. Cached 5 minutes under the tag <c>purchase-orders</c>.</summary>
public sealed record GetPurchaseOrderSummaryQuery : ICachedQuery<PoSummaryResponse>
{
    public string CacheKey => CacheKeys.For("inventory", "purchase-orders:summary");

    public IReadOnlyCollection<string> Tags => ["purchase-orders"];

    public TimeSpan? Duration => null;
}
