using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.ChangeOrderStage;

/// <summary>R9: moves an order to a stage 0..5 (If-Match) through the stage service: the status follows, the <c>stage</c> activity line is written. The same stage changes nothing.</summary>
public sealed record ChangeOrderStageCommand(Guid Id, int? Stage, uint ExpectedVersion) : ICommand<OrderResponse>, ITransactionalCommand;
