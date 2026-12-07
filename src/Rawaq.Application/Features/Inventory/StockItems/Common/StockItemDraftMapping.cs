using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

internal static class StockItemDraftMapping
{
    public static StockItemDraft ToDraft(this IStockItemDraftCommand c) =>
        new(c.Name, c.Category, c.Unit, c.MinQty ?? 0m, c.Cost ?? 0m, c.Supplier, string.IsNullOrWhiteSpace(c.MaterialKey) ? null : c.MaterialKey.Trim(), c.Active ?? true, c.LeadDays);
}
