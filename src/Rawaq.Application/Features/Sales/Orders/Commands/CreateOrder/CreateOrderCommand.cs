using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.CreateOrder;

/// <summary>
/// R1 to R5: a new order, <c>pending</c> at stage 0, dated today (Kuwait), numbered <c>ORD-YYYY-NNNNN</c> from the yearly counter, with the
/// <c>order</c> activity line, all in one transaction. The customer must be active and each product active and offered in the colour.
/// </summary>
public sealed record CreateOrderCommand(Guid CustomerId, string Site, DateOnly? DueDate, string? Notes, IReadOnlyList<OrderItemInput>? Items, Guid? ProjectId = null, string? Phase = null)
    : ICommand<OrderResponse>, ITransactionalCommand, IOrderDraftCommand;
