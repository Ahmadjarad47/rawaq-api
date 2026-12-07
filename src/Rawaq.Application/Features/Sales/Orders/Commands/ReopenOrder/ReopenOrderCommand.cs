using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.ReopenOrder;

/// <summary>R11: re-opens a cancelled order (If-Match): pending, then the status its stage gives (5 completed, above 0 in progress, 0 pending). Not cancelled is <c>Order.NotCancelled</c>.</summary>
public sealed record ReopenOrderCommand(Guid Id, uint ExpectedVersion) : ICommand<OrderResponse>, ITransactionalCommand;
