using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

internal static class PoDraftMapping
{
    public static PurchaseOrderDraft ToDraft(this IPoDraftCommand c) =>
        new(c.Supplier, c.Date ?? default, c.ExpectedDate ?? default, c.Notes, [.. (c.Lines ?? []).Select(l => new PoLineDraft(l.ItemId, l.Qty, l.UnitCost))]);
}
