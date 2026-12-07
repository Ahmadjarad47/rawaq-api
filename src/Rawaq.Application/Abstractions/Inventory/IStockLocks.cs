namespace Rawaq.Application.Abstractions.Inventory;

/// <summary>
/// Locks stock item rows for the rest of the transaction (<c>SELECT ... FOR UPDATE ORDER BY id</c>, spec 07 R6). Every command that changes balances calls it first with
/// every item it will touch, so the ascending order is the same for all of them (no deadlock) and what they read afterwards is the latest committed balance.
/// Needs an open transaction.
/// </summary>
public interface IStockLocks
{
    Task LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
