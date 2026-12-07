using Rawaq.Domain.Common;

namespace Rawaq.Application.Abstractions.Sales;

/// <summary>
/// The one way another part moves an order to a stage (production start, quality result, delivery status; spec 06 section 4.1). It takes a lock on the
/// order, applies the aggregate's stage rule (R9, so the logic stays in <c>Order.MoveToStage</c>) and writes the <c>stage</c> activity line. It does
/// <b>not</b> save: the caller must be an <c>ITransactionalCommand</c> and saves with its own change. The same stage is a success with no change and
/// no activity; a cancelled order is <c>Order.Cancelled</c>, which the caller may fail on or ignore. No <c>If-Match</c> is needed: the lock and the
/// row version stop a write over a concurrent change.
/// </summary>
public interface IOrderStageService
{
    Task<Result<StageMove>> MoveAsync(Guid orderId, int targetStage, CancellationToken cancellationToken);
}
