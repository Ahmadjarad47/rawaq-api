using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.DeleteOrderPayment;

/// <summary>R13: deletes one payment of an order (If-Match of the order; needs <c>accounting.create</c>), also on a cancelled order. A payment of another order is <c>Order.PaymentNotFound</c>.</summary>
public sealed record DeleteOrderPaymentCommand(Guid OrderId, Guid PaymentId, uint ExpectedVersion) : ICommand<OrderResponse>, ITransactionalCommand;
