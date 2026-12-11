using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.UpdateOrder;

/// <summary>
/// R6 to R8: edits an order (If-Match). The number, the order date, the payments, the stage and the status stay; a line with an id is updated, a missing
/// one is removed, a line without an id is added. A cancelled order is refused (<c>Order.Cancelled</c>) and the total may not fall under what was paid.
/// </summary>
public sealed record UpdateOrderCommand(
    Guid Id, Guid CustomerId, string Site, DateOnly? DueDate, string? Notes, IReadOnlyList<OrderItemInput>? Items, uint ExpectedVersion, Guid? ProjectId = null, string? Phase = null)
    : ICommand<OrderResponse>, ITransactionalCommand, IOrderDraftCommand;
