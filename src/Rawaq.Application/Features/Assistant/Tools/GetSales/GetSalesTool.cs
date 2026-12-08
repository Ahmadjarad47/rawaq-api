using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Insights.Sales.Common;
using Rawaq.Application.Features.Insights.Sales.Queries.GetSales;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetSales;

/// <summary>T2: sales and collections of any period, grouped (<c>GetSalesQuery</c>); grouping by customer also needs <c>customers.view</c>.</summary>
internal sealed class GetSalesTool : AssistantTool
{
    public override string Name => "get_sales";

    public override string Description =>
        "Sales (order totals by order date, cancelled excluded) and collections (payments by payment date) in KWD for any period from..to (inclusive, at most 731 days), " +
        "with totals and rows grouped by day (at most 92 days), week (weeks start on Sunday), month, door_type, product (best sellers by revenue, qty = doors sold) or customer (best customers). " +
        "For comparisons call it once per period.";

    public override string Label => "عم إقرأ المبيعات…";

    public override IReadOnlyList<string> Permissions => [P.DashboardView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("from", ToolSchema.Date("First day, inclusive.")),
        ("to", ToolSchema.Date("Last day, inclusive.")),
        ("group_by", ToolSchema.Choice("How to group the rows.", "day", "week", "month", "door_type", "product", "customer")),
        ("limit", ToolSchema.NullableInteger("Rows for door_type/product/customer, 1..50 (default 10).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: true);
        var group = read.Text("group_by") ?? "month";
        var limit = read.Limit(GetSalesQuery.DefaultLimit);
        if (!read.IsValid || range is not { } r)
        {
            return read.Failure;
        }

        if (group == "customer" && !context.Access.Has(P.CustomersView))
        {
            return ToolOutcome.NotAllowed(P.CustomersView);
        }

        var result = await AskAsync(context, new GetSalesQuery(r.From, r.To, group == "door_type" ? SalesGroups.DoorType : group, limit), cancellationToken);
        return result.IsFailure ? ToolOutcome.FromError(result.Error) : ToolOutcome.Data(result.Value);
    }
}
