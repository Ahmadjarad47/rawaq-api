using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Infrastructure.Persistence.Locking;

/// <summary><see cref="IDbLocks"/> over <c>pg_advisory_xact_lock(hashtext(key))</c>: released at commit or rollback.</summary>
public sealed class DbLocks(ApplicationDbContext db) : IDbLocks
{
    public async Task AcquireAsync(string key, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A database lock needs a transaction: call it inside IUnitOfWork.InTransactionAsync.");
        }

        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext({key}))", cancellationToken);
    }
}
