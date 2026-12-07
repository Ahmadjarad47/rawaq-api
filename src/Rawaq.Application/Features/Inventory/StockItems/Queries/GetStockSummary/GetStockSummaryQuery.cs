using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSummary;

/// <summary>The stock KPIs in one aggregate query. Cached 5 minutes under the tag <c>stock</c>.</summary>
public sealed record GetStockSummaryQuery : ICachedQuery<StockSummaryResponse>
{
    public string CacheKey => CacheKeys.For("inventory", "stock:summary");

    public IReadOnlyCollection<string> Tags => ["stock"];

    public TimeSpan? Duration => null;
}
