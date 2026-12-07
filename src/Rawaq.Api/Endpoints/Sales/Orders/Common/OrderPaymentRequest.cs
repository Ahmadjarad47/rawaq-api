using Rawaq.Domain.Sales;

namespace Rawaq.Api.Endpoints.Sales.Orders.Common;

/// <summary>The body of a payment: the amount (three decimals), the date it was paid (not in the future) and the method (cash, knet, transfer, cheque).</summary>
public sealed record OrderPaymentRequest(decimal? Amount, DateOnly? PaidOn, PaymentMethod? Method, string? Note);
