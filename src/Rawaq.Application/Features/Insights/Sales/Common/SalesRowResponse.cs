namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>
/// One row of the sales report. Time rows have every column but <c>Qty</c>; door type and product rows are the order lines
/// (<c>Sales</c> = Σ qty × unit price, <c>Qty</c> = doors sold, no <c>Collected</c>/<c>Doors</c>); customer rows are whole orders.
/// </summary>
public sealed record SalesRowResponse(string Key, string Label, decimal Sales, decimal? Collected, int Orders, int? Doors, decimal? Qty);
