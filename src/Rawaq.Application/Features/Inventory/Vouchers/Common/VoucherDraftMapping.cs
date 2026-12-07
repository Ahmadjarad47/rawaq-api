using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

internal static class VoucherDraftMapping
{
    public static VoucherDraft ToDraft(this IVoucherDraftCommand c) =>
        new(c.OrderId, c.Date ?? default, c.Note, [.. (c.Lines ?? []).Select(l => new VoucherLineDraft(l.ItemId, l.Qty))]);
}
