using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItems;
using Rawaq.Application.Features.Inventory.StockMoves.Queries.GetStockMoves;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetStockMoves;

/// <summary>T9: the stock ledger of a period (<c>GetStockMovesQuery</c>), with in/out totals per item for consumption questions.</summary>
internal sealed class GetStockMovesTool : AssistantTool
{
    public override string Name => "get_stock_moves";

    public override string Description =>
        "Stock movements (ledger) between from..to (inclusive, at most 366 days), optionally for one item (name query) or one source " +
        "(manual adjustment, opening balance, voucher-issue = material issued to production, voucher-cancel, po-receive = goods received). " +
        "Returns the latest movements (newest first) and per-item totals in and out over the listed movements. Use it for consumption and receipts.";

    public override string Label => "عم إقرأ حركات المخزون…";

    public override IReadOnlyList<string> Permissions => [P.StockView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("item_query", ToolSchema.NullableText("Item name to look up; the best match is used.")),
        ("source", ToolSchema.NullableChoice("Movement source.", "manual", "opening", "voucher-issue", "voucher-cancel", "po-receive")),
        ("from", ToolSchema.Date("First day, inclusive.")),
        ("to", ToolSchema.Date("Last day, inclusive.")),
        ("limit", ToolSchema.NullableInteger("Movements to list, 1..50 (default 50).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: true, maxDays: 366);
        var limit = read.Limit(50);
        if (!read.IsValid || range is not { } r)
        {
            return read.Failure;
        }

        Guid? itemId = null;
        string? itemName = null;
        if (read.Text("item_query") is { } query)
        {
            var items = await AskAsync(context, new GetStockItemsQuery(new StockFilter(query, null, null, null, null, "name"), 1, 1), cancellationToken);
            if (items.IsFailure)
            {
                return ToolOutcome.FromError(items.Error);
            }

            if (items.Value.Items.Count == 0)
            {
                return ToolOutcome.Invalid($"ما لقيت صنف مخزون باسم «{query}».");
            }

            (itemId, itemName) = (items.Value.Items[0].Id, items.Value.Items[0].Name);
        }

        var result = await AskAsync(context, new GetStockMovesQuery(itemId, null, read.Text("source"), r.From, r.To, null, limit), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        var moves = result.Value.Items;
        return ToolOutcome.Data(new
        {
            item = itemName,
            from = r.From,
            to = r.To,
            hasMore = result.Value.HasMore,
            totalsByItem = moves.GroupBy(m => (m.ItemName, m.Unit))
                .Select(g => new { itemName = g.Key.ItemName, unit = g.Key.Unit, @in = g.Where(m => m.Delta > 0).Sum(m => m.Delta), @out = -g.Where(m => m.Delta < 0).Sum(m => m.Delta) }),
            rows = moves.Select(m => new { m.Date, m.ItemName, m.Unit, kind = ToolText.Kebab(m.Kind), m.Delta, m.BalanceAfter, source = ToolText.Kebab(m.Source), m.Ref }),
        });
    }
}
