namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>Sales of one active door type (lines at their unit price, orders not cancelled) and its whole percentage of the total over the active types.</summary>
public sealed record SalesByTypeResponse(string Type, decimal Value, int Pct);
