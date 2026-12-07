using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Insights.Profit.Queries.GetProfit;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetProfit;

/// <summary>T3: profit of any period (<c>GetProfitQuery</c> with a range).</summary>
internal sealed class GetProfitTool : AssistantTool
{
    public override string Name => "get_profit";

    public override string Description =>
        "Profit of the orders dated from..to (inclusive, at most 731 days, cancelled excluded) in KWD: revenue, cost (from product cost profiles), profit and margin %, " +
        "how many orders were costed and how many are missing a cost profile (those are left out of the totals), the profit by door type and by the best customers.";

    public override string Label => "عم إقرأ الأرباح…";

    public override IReadOnlyList<string> Permissions => [P.AccountingView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("from", ToolSchema.Date("First order date, inclusive.")),
        ("to", ToolSchema.Date("Last order date, inclusive.")),
        ("customer_limit", ToolSchema.NullableInteger("Customers to list, 1..50 (default 8).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: true);
        var limit = read.Number("customer_limit", 1, GetProfitQuery.MaxCustomerLimit);
        if (!read.IsValid || range is not { } r)
        {
            return read.Failure;
        }

        var result = await AskAsync(context, new GetProfitQuery(null, limit, context.Today, r.From, r.To), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        var p = result.Value;
        return ToolOutcome.Data(new
        {
            from = p.From,
            to = p.To,
            p.Stats,
            byDoorType = p.ByType,
            byCustomer = p.ByCustomer.Select(c => new { c.CustomerName, c.Qty, c.Revenue, c.Cost, c.Profit, c.MarginPct }),
        });
    }
}
