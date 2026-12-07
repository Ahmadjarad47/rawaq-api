using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrderById;
using Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetOrder;

/// <summary>T7: one order by its number (<c>GetOrdersQuery</c> then <c>GetOrderByIdQuery</c>), without phone or notes (R10).</summary>
internal sealed class GetOrderTool : AssistantTool
{
    public override string Name => "get_order";

    public override string Description =>
        "One order by its number (for example ORD-2026-00012): customer, status, stage, dates, days late, totals, lines (product, size, color, qty, unit price) and payments.";

    public override string Label => "عم إقرأ تفاصيل الطلب…";

    public override IReadOnlyList<string> Permissions => [P.OrdersView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(("order_no", ToolSchema.Text("The order number.")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var number = new ToolInput(input).Text("order_no");
        if (number is null)
        {
            return ToolOutcome.Invalid("اكتب رقم الطلب.");
        }

        var filter = new OrderFilter("all", null, null, null, null, null, null, null, number, "newest");
        var found = await AskAsync(context, new GetOrdersQuery(filter, 1, 5), cancellationToken);
        if (found.IsFailure)
        {
            return ToolOutcome.FromError(found.Error);
        }

        var match = found.Value.Items.FirstOrDefault(o => string.Equals(o.No, number, StringComparison.OrdinalIgnoreCase))
            ?? (found.Value.Items.Count == 1 ? found.Value.Items[0] : null);
        if (match is null)
        {
            return ToolOutcome.Invalid($"ما لقيت طلب بالرقم {number}.");
        }

        var result = await AskAsync(context, new GetOrderByIdQuery(match.Id), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        var o = result.Value;
        return ToolOutcome.Data(new
        {
            orderNo = o.No,
            o.CustomerName,
            status = o.StatusKey,
            o.StageKey,
            o.OrderDate,
            o.DueDate,
            o.LateDays,
            o.DoorCount,
            o.Total,
            o.Paid,
            o.Due,
            o.PaymentState,
            stageChangedAt = o.StageChangedAt,
            items = o.Items.Select(i => new { product = i.ProductName, i.Color, i.Width, i.Height, i.Qty, i.UnitPrice, i.LineTotal }),
            payments = o.Payments.Select(p => new { p.PaidOn, p.Amount, method = ToolText.Kebab(p.Method) }),
        });
    }
}
