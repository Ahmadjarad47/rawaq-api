using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

internal sealed class CreatePurchaseOrderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, PoNumbers numbers)
    : ICommandHandler<CreatePurchaseOrderCommand, PoResponse>
{
    public async ValueTask<Result<PoResponse>> Handle(CreatePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var draft = command.ToDraft();
        if (PurchaseOrder.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureItemsAsync(draft.Lines.Select(l => l.ItemId), cancellationToken) is { IsFailure: true } items)
        {
            return items.Error;
        }

        var created = PurchaseOrder.Create(await numbers.NextAsync(cancellationToken), draft);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.PurchaseOrders.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await PoReader.LoadAsync(db, created.Value.Id, cancellationToken) ?? throw new InvalidOperationException("The purchase order that was just saved is missing.");
    }
}
