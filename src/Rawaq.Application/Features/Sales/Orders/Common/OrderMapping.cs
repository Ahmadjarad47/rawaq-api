using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

internal static class OrderMapping
{
    /// <summary>R16: the derived values (status key, late days, payment state, stage key) for today.</summary>
    public static OrderListItem ToItem(this OrderRow r, DateOnly today) => new(
        r.Id,
        r.No,
        r.CustomerId,
        r.CustomerName,
        r.Site,
        r.Status,
        OrderRules.StatusKey(r.Status, r.DueDate, today),
        r.Stage,
        OrderStages.Key(r.Stage),
        r.OrderDate,
        r.DueDate,
        OrderRules.LateDays(r.Status, r.DueDate, today),
        r.DoorCount,
        r.Total,
        r.Paid,
        r.Total - r.Paid,
        OrderRules.PaymentState(r.Total, r.Paid),
        r.InvoiceNo,
        r.InvoicedAt,
        r.Version,
        r.ProjectId,
        r.Phase);

    public static OrderDraft ToDraft(this IOrderDraftCommand command) => new(
        command.CustomerId,
        command.Site,
        command.DueDate ?? default,
        command.Notes,
        [.. (command.Items ?? []).Select(i => new OrderItemDraft(i.Id, i.ProductId, (int)Math.Clamp(i.Qty, 0m, int.MaxValue), i.UnitPrice, i.Color, i.Width, i.Height))],
        command.ProjectId,
        command.Phase);
}
