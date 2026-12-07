namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>R4/R5 of part 09 on a period: sales by <c>order_date</c>, collected by <c>paid_on</c>, cancelled orders out.</summary>
public sealed record SalesTotalsResponse(decimal Sales, decimal Collected, int Orders, int Doors);
