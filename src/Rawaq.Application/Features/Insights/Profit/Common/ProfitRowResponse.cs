namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>R8 (the front end <c>groupProfit</c>): only the lines whose product has a cost profile. <c>Key</c> is the door type code.</summary>
public sealed record ProfitRowResponse(string Key, long Qty, decimal Revenue, decimal Cost, decimal Profit, decimal MarginPct);
