using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.CreateOrder;

internal sealed class CreateOrderCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IOrderNumbers numbers,
    IActivityLog activity,
    IClock clock,
    IEnumerable<IOrderCreatedObserver> observers) : ICommandHandler<CreateOrderCommand, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        var draft = command.ToDraft();
        if (Order.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureCustomerAsync(draft.CustomerId, null, cancellationToken) is { IsFailure: true } customer)
        {
            return customer.Error;
        }

        if (await db.EnsureItemsAsync(draft.Items, null, cancellationToken) is { IsFailure: true } items)
        {
            return items.Error;
        }

        if (await db.EnsureProjectAsync(draft.ProjectId, draft.CustomerId, null, clock.UtcNow, cancellationToken) is { IsFailure: true } project)
        {
            return project.Error;
        }

        var today = clock.Today;
        var created = Order.Create(await numbers.NextAsync(today, cancellationToken), draft, today, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var order = created.Value;
        db.Orders.Add(order);
        activity.Write(ActivityKind.Order, ActivityTexts.OrderCreated(order.No), new ActivitySubject("orders", order.Id, order.No));

        // Part 27: the parts that react to a new order (the tracking link message) add their rows to this save.
        foreach (var observer in observers)
        {
            await observer.OnOrderCreatedAsync(order, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OrderReader.LoadAsync(db, order.Id, today, cancellationToken) ?? throw new InvalidOperationException("The order that was just saved is missing.");
    }
}
