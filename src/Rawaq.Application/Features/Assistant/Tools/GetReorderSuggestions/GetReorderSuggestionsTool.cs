using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetReorderSuggestions;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetReorderSuggestions;

/// <summary>T10: what to buy, by supplier (<c>GetReorderSuggestionsQuery</c> with the BOM needs of open orders).</summary>
internal sealed class GetReorderSuggestionsTool : AssistantTool
{
    public override string Name => "get_reorder_suggestions";

    public override string Description =>
        "Suggested purchases grouped by supplier: items under their minimum or short for the materials the open orders need (from the bills of materials), " +
        "with the quantity to order, unit cost, the reason and the total per supplier (KWD).";

    public override string Label => "عم إحسب اقتراحات الشراء…";

    public override IReadOnlyList<string> Permissions => [P.PurchasingView];

    public override JsonElement InputSchema => ToolSchema.Empty;

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var result = await AskAsync(context, new GetReorderSuggestionsQuery(true), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        return ToolOutcome.Data(new
        {
            suppliers = result.Value.Select(s => new
            {
                s.Supplier,
                s.Total,
                lines = s.Lines.Select(l => new { l.ItemName, l.Qty, l.Unit, l.UnitCost, l.Reason }),
            }),
        });
    }
}
