namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>A creation month (<c>YYYY-MM</c>, every month of the period, empty ones as zeros) with the quotes created in it and how they ended so far.</summary>
public sealed record WinLossMonthResponse(string Month, int Created, int Converted, int Lost, decimal WinRatePct);
