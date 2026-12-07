using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;

internal sealed class UpdatePurchaseOrderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock, IUserContext user)
    : ICommandHandler<UpdatePurchaseOrderCommand, PoResponse>
{
    public async ValueTask<Result<PoResponse>> Handle(UpdatePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(PoLocks.For(command.Id), cancellationToken);
        var order = await db.PurchaseOrders.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);
        if (order is null)
        {
            return PurchaseOrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (order.Status != PurchaseOrderStatus.Draft)
        {
            return PurchaseOrderErrors.NotEditable;
        }

        var draft = command.ToDraft();
        if (PurchaseOrder.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureItemsAsync(draft.Lines.Select(l => l.ItemId), cancellationToken) is { IsFailure: true } items)
        {
            return items.Error;
        }

        if (order.ApplyDraft(draft, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await PoReader.LoadAsync(db, order.Id, cancellationToken) ?? throw new InvalidOperationException("The purchase order that was just saved is missing.");
    }
}
