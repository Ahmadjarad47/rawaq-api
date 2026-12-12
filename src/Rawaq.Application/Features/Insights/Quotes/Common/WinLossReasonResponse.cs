namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>A loss reason: the lookup code with its names, how many lost quotes, their value and the share of all the lost quotes in percent.</summary>
public sealed record WinLossReasonResponse(string Code, string Ar, string En, int Count, decimal Value, decimal Pct);
