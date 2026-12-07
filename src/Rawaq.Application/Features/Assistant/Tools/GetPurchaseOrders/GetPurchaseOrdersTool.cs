using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrders;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderSummary;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetPurchaseOrders;

/// <summary>T11: purchase orders (<c>GetPurchaseOrderSummaryQuery</c> + <c>GetPurchaseOrdersQuery</c>).</summary>
internal sealed class GetPurchaseOrdersTool : AssistantTool
{
    public override string Name => "get_purchase_orders";

    public override string Description =>
        "Purchase orders to suppliers: a summary (open count and value in KWD, count by status) and the latest orders of a status " +
        "(draft, sent = waiting for delivery, received, cancelled) with supplier, dates, expected date and total.";

    public override string Label => "عم إقرأ أوامر الشراء…";

    public override IReadOnlyList<string> Permissions => [P.PurchasingView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("status", ToolSchema.NullableChoice("Purchase order status.", "draft", "sent", "received", "cancelled")),
        ("limit", ToolSchema.NullableInteger("Orders to list, 1..50 (default 20).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var limit = read.Limit(20);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var summary = await AskAsync(context, new GetPurchaseOrderSummaryQuery(), cancellationToken);
        if (summary.IsFailure)
        {
            return ToolOutcome.FromError(summary.Error);
        }

        var list = await AskAsync(context, new GetPurchaseOrdersQuery(read.Text("status"), null, null, 1, limit), cancellationToken);
        if (list.IsFailure)
        {
            return ToolOutcome.FromError(list.Error);
        }

        return ToolOutcome.Data(new
        {
            summary = summary.Value,
            matching = list.Value.Total,
            rows = list.Value.Items.Select(p => new { p.No, p.Supplier, p.Date, p.ExpectedDate, status = ToolText.Kebab(p.Status), p.Total, p.LineCount }),
        });
    }
}
