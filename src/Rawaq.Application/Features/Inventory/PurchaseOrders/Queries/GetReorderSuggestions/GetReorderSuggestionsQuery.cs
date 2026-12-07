using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetReorderSuggestions;

/// <summary>
/// R18: the reorder suggestions grouped by supplier, sorted by supplier name, each line with its reason (<c>low</c> or <c>bom</c>) and each supplier with its total. <c>IncludeBom</c> adds the shortage
/// of the active orders. Cached 1 minute under <c>stock</c> and <c>purchase-orders</c> (and <c>orders</c> and <c>master-data</c> with the BOM demand).
/// </summary>
public sealed record GetReorderSuggestionsQuery(bool IncludeBom) : ICachedQuery<IReadOnlyList<SupplierSuggestion>>
{
    public string CacheKey => CacheKeys.For("inventory", "reorder-suggestions", ("bom", IncludeBom));

    public IReadOnlyCollection<string> Tags => IncludeBom ? ["stock", "purchase-orders", "orders", "master-data", "boms"] : ["stock", "purchase-orders"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(1);
}
