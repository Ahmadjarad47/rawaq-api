using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetLateOrders;

/// <summary>T5: the overdue orders (<c>GetOrdersQuery</c>, status <c>overdue</c>, by due date).</summary>
internal sealed class GetLateOrdersTool : AssistantTool
{
    public override string Name => "get_late_orders";

    public override string Description =>
        "Orders that are late today: still pending or in progress with a due date before today. Returns the count and the orders, oldest due date first, " +
        "with days late, production stage, total and amount still due (KWD).";

    public override string Label => "عم إقرأ الطلبات المتأخرة…";

    public override IReadOnlyList<string> Permissions => [P.OrdersView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(("limit", ToolSchema.NullableInteger("Orders to list, 1..50 (default 20).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var limit = read.Limit(20);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var filter = new OrderFilter("overdue", null, null, null, null, null, null, null, null, "due");
        var result = await AskAsync(context, new GetOrdersQuery(filter, 1, limit), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        return ToolOutcome.Data(new
        {
            count = result.Value.Total,
            rows = result.Value.Items.Select(o => new { orderNo = o.No, o.CustomerName, o.DueDate, o.LateDays, o.StageKey, o.DoorCount, o.Total, o.Due }),
        });
    }
}
