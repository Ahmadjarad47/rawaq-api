namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>
/// The totals of the quotes created in the period: how many, how they ended, the ones still open (of which expired), the win rate (<c>converted / (converted + lost)</c>, 0 when there are
/// none) with the values and the average days from creation to conversion.
/// </summary>
public sealed record WinLossTotalsResponse(
    int Created, int Converted, int Lost, int Open, int Expired, decimal WinRatePct, decimal ConvertedValue, decimal LostValue, decimal AvgDaysToConvert);
