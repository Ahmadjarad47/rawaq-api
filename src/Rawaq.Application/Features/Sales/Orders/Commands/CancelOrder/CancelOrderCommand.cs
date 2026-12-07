using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.CancelOrder;

/// <summary>R10: cancels an order that is not cancelled (If-Match); the stage and the data stay. A second cancel is <c>Order.AlreadyCancelled</c>.</summary>
public sealed record CancelOrderCommand(Guid Id, uint ExpectedVersion) : ICommand<OrderResponse>, ITransactionalCommand;
