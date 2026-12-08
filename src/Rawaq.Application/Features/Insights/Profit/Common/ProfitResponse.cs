namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>
/// The profit and loss of a period: <c>From</c> is the first day counted (null for <c>all</c>), <c>To</c> the last one (null = up to today);
/// <c>Period</c> is <c>custom</c> for an explicit range (spec 11).
/// </summary>
public sealed record ProfitResponse(
    string Period,
    DateOnly? From,
    ProfitStatsResponse Stats,
    IReadOnlyList<ProfitRowResponse> ByType,
    IReadOnlyList<CustomerProfitRowResponse> ByCustomer,
    DateOnly? To = null);
