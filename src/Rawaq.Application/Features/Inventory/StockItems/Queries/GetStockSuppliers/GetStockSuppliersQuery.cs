using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSuppliers;

/// <summary>The distinct supplier names of the stock items, sorted. Cached 5 minutes under the tag <c>stock</c>.</summary>
public sealed record GetStockSuppliersQuery : ICachedQuery<IReadOnlyList<string>>
{
    public string CacheKey => CacheKeys.For("inventory", "stock:suppliers");

    public IReadOnlyCollection<string> Tags => ["stock"];

    public TimeSpan? Duration => null;
}
