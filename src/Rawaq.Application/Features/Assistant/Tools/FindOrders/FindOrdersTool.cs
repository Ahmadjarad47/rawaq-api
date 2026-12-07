using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.FindOrders;

/// <summary>T6: a filtered order list (<c>GetOrdersQuery</c>).</summary>
internal sealed class FindOrdersTool : AssistantTool
{
    public override string Name => "find_orders";

    public override string Description =>
        "Search orders with filters: status (overdue = late active orders), production stage 0..5, payment state, order date from..to, due within N days, " +
        "a text query (order number or customer name) and sort (newest, due, amount). Returns the total matching and up to 'limit' orders.";

    public override string Label => "عم دوّر بالطلبات…";

    public override IReadOnlyList<string> Permissions => [P.OrdersView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("status", ToolSchema.NullableChoice("Order status.", "pending", "in-progress", "completed", "cancelled", "overdue")),
        ("stage", ToolSchema.NullableInteger("Production stage 0..5 (0 new, 1 cutting, 2 assembly, 3 finishing, 4 ready, 5 delivered).")),
        ("pay", ToolSchema.NullableChoice("Payment state.", "unpaid", "partial", "paid")),
        ("from", ToolSchema.NullableDate("First order date, inclusive.")),
        ("to", ToolSchema.NullableDate("Last order date, inclusive.")),
        ("due_within_days", ToolSchema.NullableInteger("Only active orders due within this many days, 0..90.")),
        ("query", ToolSchema.NullableText("Order number or customer name.")),
        ("sort", ToolSchema.NullableChoice("Sort order.", "newest", "due", "amount")),
        ("limit", ToolSchema.NullableInteger("Orders to list, 1..50 (default 20).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: false);
        var stage = read.Number("stage", 0, 5);
        var dueWithin = read.Number("due_within_days", 0, 90);
        var limit = read.Limit(20);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var filter = new OrderFilter(read.Text("status"), null, read.Text("pay"), stage, null, dueWithin, range?.From, range?.To, read.Text("query"), read.Text("sort") ?? "newest");
        var result = await AskAsync(context, new GetOrdersQuery(filter, 1, limit), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        return ToolOutcome.Data(new
        {
            total = result.Value.Total,
            rows = result.Value.Items.Select(o => new
            {
                orderNo = o.No,
                o.CustomerName,
                o.OrderDate,
                o.DueDate,
                status = o.StatusKey,
                o.StageKey,
                o.DoorCount,
                o.Total,
                o.Paid,
                o.Due,
                o.LateDays,
            }),
        });
    }
}
