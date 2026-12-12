namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>The win/loss report (spec 22 R14, R15): the quotes created from <c>From</c> to <c>To</c> (Kuwait days), by reason of loss, by source and by month.</summary>
public sealed record WinLossResponse(
    DateOnly From,
    DateOnly To,
    WinLossTotalsResponse Totals,
    IReadOnlyList<WinLossReasonResponse> ByReason,
    IReadOnlyList<WinLossSourceResponse> BySource,
    IReadOnlyList<WinLossMonthResponse> ByMonth);
