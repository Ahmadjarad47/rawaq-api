namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The stock KPIs: every item (<c>Count</c>), the value of all of them (<c>qty x cost</c>), and the active items that are low (above zero, at or below the minimum) or out.</summary>
public sealed record StockSummaryResponse(int Count, decimal Value, int Low, int Out);
