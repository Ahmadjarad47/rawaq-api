namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>The profit and loss of a period: <c>From</c> is the first day counted (null for <c>all</c>).</summary>
public sealed record ProfitResponse(
    string Period,
    DateOnly? From,
    ProfitStatsResponse Stats,
    IReadOnlyList<ProfitRowResponse> ByType,
    IReadOnlyList<CustomerProfitRowResponse> ByCustomer);
