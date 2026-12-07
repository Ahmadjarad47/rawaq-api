using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Inventory;

/// <summary>
/// <see cref="IStockLocks"/> over <c>SELECT ... FOR UPDATE</c> with <c>ORDER BY id</c> (spec 07 R6): the sort comes before the row locks, so every transaction takes
/// the rows in the same order and two of them can never wait for each other (no deadlock). Released at commit or rollback.
/// </summary>
public sealed class StockLocks(ApplicationDbContext db) : IStockLocks
{
    public async Task LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return;
        }

        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row lock needs a transaction: call it inside IUnitOfWork.InTransactionAsync.");
        }

        var array = ids.Distinct().ToArray();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM inventory.stock_items WHERE id = ANY({array}) ORDER BY id FOR UPDATE", cancellationToken);
    }
}
