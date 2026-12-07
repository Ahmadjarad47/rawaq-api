namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary><c>Count</c> items at or below their minimum, <c>Out</c> of them at zero, and the first few (the empty ones first).</summary>
public sealed record LowStockResponse(int Count, int Out, IReadOnlyList<LowStockItemResponse> Top);
