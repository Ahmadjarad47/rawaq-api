using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.UpdateOrder;

internal sealed class UpdateOrderCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IAfterCommit afterCommit,
    IClock clock,
    IUserContext user) : ICommandHandler<UpdateOrderCommand, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(UpdateOrderCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(OrderLocks.For(command.Id), cancellationToken);
        var order = await db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == command.Id, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (!order.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return OrderErrors.Cancelled;
        }

        var draft = command.ToDraft();
        if (Order.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureCustomerAsync(draft.CustomerId, order.CustomerId, cancellationToken) is { IsFailure: true } customer)
        {
            return customer.Error;
        }

        if (await db.EnsureItemsAsync(draft.Items, order.Items, cancellationToken) is { IsFailure: true } items)
        {
            return items.Error;
        }

        var previousProject = order.ProjectId;
        if (await db.EnsureProjectAsync(draft.ProjectId, draft.CustomerId, previousProject, clock.UtcNow, cancellationToken) is { IsFailure: true } project)
        {
            return project.Error;
        }

        var previousCustomer = order.CustomerId;
        if (order.ApplyDraft(draft, clock.UtcNow, user.UserId) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        if (previousCustomer != order.CustomerId)
        {
            // The change map drops the new customer's statistics; the old customer's must go too.
            afterCommit.InvalidateTags("customers:" + previousCustomer);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderReader.LoadAsync(db, order.Id, clock.Today, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
