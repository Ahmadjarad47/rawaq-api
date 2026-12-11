using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>A payment on an order.</summary>
public sealed record OrderPaymentResponse(Guid Id, decimal Amount, DateOnly PaidOn, PaymentMethod Method, string ReceiptNo, string? Note, DateTimeOffset CreatedAt);
