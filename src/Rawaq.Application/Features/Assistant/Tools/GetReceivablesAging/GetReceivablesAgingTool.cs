using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Insights.Receivables.Queries.GetReceivablesAging;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetReceivablesAging;

/// <summary>T4: who owes money and for how long (<c>GetReceivablesAgingQuery</c>).</summary>
internal sealed class GetReceivablesAgingTool : AssistantTool
{
    public override string Name => "get_receivables_aging";

    public override string Description =>
        "Unpaid balances (KWD) of non-cancelled orders by customer, aged by order date: b30 (0-30 days), b60 (31-60), b90 (over 60), with totals. Rows sorted by total owed, largest first.";

    public override string Label => "عم إقرأ الذمم المستحقة…";

    public override IReadOnlyList<string> Permissions => [P.AccountingView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(("limit", ToolSchema.NullableInteger("Customers to list, 1..50 (default 15).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var limit = read.Limit(15);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var result = await AskAsync(context, new GetReceivablesAgingQuery(context.Today), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        var a = result.Value;
        return ToolOutcome.Data(new
        {
            a.Totals,
            customers = a.Rows.Count,
            rows = a.Rows.Take(limit).Select(r => new { r.CustomerName, r.B30, r.B60, r.B90, r.Total }),
        });
    }
}
