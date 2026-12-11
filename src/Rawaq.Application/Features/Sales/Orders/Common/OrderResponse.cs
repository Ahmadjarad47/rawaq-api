using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// One order with its lines, payments and the quote it came from (null when it did not come from one). The first fields are the list row's (R16);
/// <c>Version</c> is the ETag.
/// </summary>
public sealed record OrderResponse(
    Guid Id,
    string No,
    Guid CustomerId,
    string CustomerName,
    string? CustomerPhone,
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
    string? Notes,
    string? InvoiceNo,
    DateTimeOffset? InvoicedAt,
    IReadOnlyList<OrderItemResponse> Items,
    IReadOnlyList<OrderPaymentResponse> Payments,
    OrderQuoteRef? Quote,
    DateTimeOffset StageChangedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset CreatedAt,
    uint Version);
