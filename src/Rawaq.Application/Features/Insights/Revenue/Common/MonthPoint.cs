namespace Rawaq.Application.Features.Insights.Revenue.Common;

/// <summary>One month of the revenue chart: <c>Month</c> is <c>YYYY-MM</c>; sales by order date, collected by payment date.</summary>
public sealed record MonthPoint(string Month, decimal Sales, decimal Collected);
