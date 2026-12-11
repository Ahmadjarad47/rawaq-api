using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// An order row of the list (R16). <c>StatusKey</c> is the derived status (<c>overdue</c> for a late active order), <c>LateDays</c> is today minus the due date
/// for a late order and 0 otherwise, <c>PaymentState</c> is <c>unpaid</c>, <c>partial</c> or <c>paid</c>, <c>StageKey</c> is the stage name (<c>measure</c>..<c>installed</c>).
/// <c>ProjectId</c> and <c>Phase</c> are the contract project and the phase of the order (spec 20). <c>Items</c> and <c>Payments</c> are filled only when the list asks for them with <c>include</c> (same shapes as the detail), otherwise null.
/// </summary>
public sealed record OrderListItem(
    Guid Id,
    string No,
    Guid CustomerId,
    string CustomerName,
    string Site,
    OrderStatus Status,
    string StatusKey,
    int Stage,
    string StageKey,
    DateOnly OrderDate,
    DateOnly DueDate,
    int LateDays,
    int DoorCount,
    decimal Total,
    decimal Paid,
    decimal Due,
    string PaymentState,
    string? InvoiceNo,
    DateTimeOffset? InvoicedAt,
    uint Version,
    Guid? ProjectId,
    string? Phase,
    IReadOnlyList<OrderItemResponse>? Items = null,
    IReadOnlyList<OrderPaymentResponse>? Payments = null);
