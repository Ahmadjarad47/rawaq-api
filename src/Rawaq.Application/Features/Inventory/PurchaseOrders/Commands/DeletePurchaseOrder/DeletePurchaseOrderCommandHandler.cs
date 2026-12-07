using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.DeletePurchaseOrder;

internal sealed class DeletePurchaseOrderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks) : ICommandHandler<DeletePurchaseOrderCommand>
{
    public async ValueTask<Result> Handle(DeletePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(PoLocks.For(command.Id), cancellationToken);
        var order = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);
        if (order is null)
        {
            return PurchaseOrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (order.CanDelete() is { IsFailure: true } refused)
        {
            return refused;
        }

        db.PurchaseOrders.Remove(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
