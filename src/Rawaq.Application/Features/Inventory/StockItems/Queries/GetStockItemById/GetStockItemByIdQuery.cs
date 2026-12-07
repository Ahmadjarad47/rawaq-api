using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItemById;

/// <summary>One stock item (ETag, 404 when missing). Cached 5 minutes under the tag <c>stock:{id}</c>.</summary>
public sealed record GetStockItemByIdQuery(Guid Id) : ICachedQuery<StockItemResponse>
{
    public string CacheKey => CacheKeys.For("inventory", "stock", ("id", Id));

    public IReadOnlyCollection<string> Tags => [$"stock:{Id}"];

    public TimeSpan? Duration => null;
}
