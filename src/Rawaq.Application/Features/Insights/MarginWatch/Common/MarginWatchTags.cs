namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>The cache tags that drop the cached margin watch: a change of the stock items, BOMs, cost profiles, quotes, orders, products or settings.</summary>
internal static class MarginWatchTags
{
    public static readonly IReadOnlyCollection<string> All = ["stock", "boms", "cost-profiles", "quotes", "orders", "settings", "products"];
}
