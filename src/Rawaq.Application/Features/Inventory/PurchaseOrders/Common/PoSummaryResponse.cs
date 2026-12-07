namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>The purchase KPIs: how many orders are open (draft or sent) and their total value, and the number of orders in every status (all four keys, zero when none).</summary>
public sealed record PoSummaryResponse(int OpenCount, decimal OpenValue, IReadOnlyDictionary<string, int> ByStatus);
