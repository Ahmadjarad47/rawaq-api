using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Orders.Commands.ChangeOrderStage;

internal sealed class ChangeOrderStageCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, OrderStageService stages, IClock clock)
    : ICommandHandler<ChangeOrderStageCommand, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(ChangeOrderStageCommand command, CancellationToken cancellationToken)
    {
        var moved = await stages.MoveAsync(command.Id, command.Stage!.Value, command.ExpectedVersion, command.NotifyCustomer, cancellationToken);
        if (moved.IsFailure)
        {
            return moved.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderReader.LoadAsync(db, command.Id, clock.Today, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
