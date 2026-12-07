using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Sales.Orders.Commands.DeleteOrder;

/// <summary>
/// R15: deletes an order with its lines (If-Match). Refused with <c>Order.HasPayments</c> when it has payments, and with <c>Order.InUse</c> and the per-source
/// numbers when another part points at it. An order that came from a quote sends that quote back to <c>contacted</c> with no order, in the same transaction.
/// </summary>
public sealed record DeleteOrderCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
