namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>R7 (the front end <c>profitStats</c>): the orders whose every line has a cost profile are counted; the others are only counted as missing a cost.</summary>
public sealed record ProfitStatsResponse(decimal Revenue, decimal Cost, decimal Profit, decimal MarginPct, int OrdersCosted, int OrdersMissingCost);
