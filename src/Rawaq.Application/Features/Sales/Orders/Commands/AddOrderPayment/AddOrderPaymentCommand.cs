using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.AddOrderPayment;

/// <summary>
/// R12: adds a payment to an order (If-Match of the order; needs <c>accounting.create</c>): not on a cancelled order, the amount above zero and no more than
/// the remaining amount (rounded to three decimals), the date not in the future, the method one of cash, knet, transfer, cheque. Writes the <c>payment</c> activity line.
/// </summary>
public sealed record AddOrderPaymentCommand(Guid OrderId, decimal? Amount, DateOnly? PaidOn, PaymentMethod? Method, string? Note, uint ExpectedVersion)
    : ICommand<OrderResponse>, ITransactionalCommand;
