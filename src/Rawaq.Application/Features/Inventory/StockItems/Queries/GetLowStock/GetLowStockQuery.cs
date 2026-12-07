using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetLowStock;

/// <summary>
/// The active items at or below their minimum (the out ones too), the emptiest first (<c>qty / min</c>), at most <c>Limit</c> (50 by default, 200 at most). Read through the partial index
/// <c>ix_stock_items_low</c>. Cached 5 minutes under the tag <c>stock</c>.
/// </summary>
public sealed record GetLowStockQuery(int? Limit) : ICachedQuery<IReadOnlyList<StockItemResponse>>
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public string CacheKey => CacheKeys.For("inventory", "stock:low", ("limit", Limit));

    public IReadOnlyCollection<string> Tags => ["stock"];

    public TimeSpan? Duration => null;
}
