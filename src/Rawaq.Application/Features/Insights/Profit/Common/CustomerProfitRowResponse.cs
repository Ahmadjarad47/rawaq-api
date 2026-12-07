namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>A profit row of one customer: <c>Key</c> is the customer id.</summary>
public sealed record CustomerProfitRowResponse(Guid Key, string CustomerName, long Qty, decimal Revenue, decimal Cost, decimal Profit, decimal MarginPct);
