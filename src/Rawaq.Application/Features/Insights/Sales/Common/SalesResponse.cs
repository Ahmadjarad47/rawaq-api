namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>The sales of a period: the totals and one row per bucket (time, oldest first) or per door type, product or customer (best first).</summary>
public sealed record SalesResponse(DateOnly From, DateOnly To, string GroupBy, SalesTotalsResponse Totals, IReadOnlyList<SalesRowResponse> Rows);
