namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>An active stock item at or below its minimum; <c>Level</c> is <c>low</c> or <c>out</c>.</summary>
public sealed record LowStockItemResponse(Guid Id, string Name, decimal Qty, decimal MinQty, string Unit, string Level);
