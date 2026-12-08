using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItems;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSummary;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetInventory;

/// <summary>T8: stock summary and items (<c>GetStockSummaryQuery</c> + <c>GetStockItemsQuery</c>).</summary>
internal sealed class GetInventoryTool : AssistantTool
{
    public override string Name => "get_inventory";

    public override string Description =>
        "Current stock: a summary (active items, stock value at cost in KWD, how many are low and out) and the items matching a level (ok, low = under the minimum, out = zero), " +
        "a category, a text query (item name or supplier) and a sort (name, qty, value), each with qty, minimum, unit, level and value.";

    public override string Label => "عم إقرأ المخزون…";

    public override IReadOnlyList<string> Permissions => [P.StockView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("level", ToolSchema.NullableChoice("Stock level.", "ok", "low", "out")),
        ("category", ToolSchema.NullableText("Stock category code.")),
        ("query", ToolSchema.NullableText("Item name or supplier.")),
        ("sort", ToolSchema.NullableChoice("Sort order; value and qty sort largest first.", "name", "qty", "value")),
        ("limit", ToolSchema.NullableInteger("Items to list, 1..50 (default 25).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var limit = read.Limit(25);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var summary = await AskAsync(context, new GetStockSummaryQuery(), cancellationToken);
        if (summary.IsFailure)
        {
            return ToolOutcome.FromError(summary.Error);
        }

        var sort = read.Text("sort") switch
        {
            "qty" => "-qty",
            "value" => "-value",
            _ => "name",
        };
        var filter = new StockFilter(read.Text("query"), read.Text("category"), read.Text("level"), true, null, sort);
        var items = await AskAsync(context, new GetStockItemsQuery(filter, 1, limit), cancellationToken);
        if (items.IsFailure)
        {
            return ToolOutcome.FromError(items.Error);
        }

        return ToolOutcome.Data(new
        {
            summary = summary.Value,
            matching = items.Value.Total,
            rows = items.Value.Items.Select(s => new { s.Name, s.Category, s.Unit, s.Qty, s.MinQty, s.Level, s.Value, s.Supplier }),
        });
    }
}
