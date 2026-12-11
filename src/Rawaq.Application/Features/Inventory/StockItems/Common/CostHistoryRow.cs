namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>One row of the price history of a stock item, the newest first: the old and new cost, the change as a percentage of the old cost, what made it (<c>manual</c>, <c>po-receive</c>, <c>import</c>), the purchase order number when there is one, when, and who.</summary>
public sealed record CostHistoryRow(decimal OldCost, decimal NewCost, decimal ChangePct, string Source, string? SourceRef, DateTimeOffset ChangedAt, string? ChangedByName);
