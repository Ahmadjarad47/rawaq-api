using Rawaq.Domain.Common;

namespace Rawaq.Application.Abstractions.Data;

/// <summary>
/// Commits changes in one database transaction. Every <see cref="SaveChangesAsync"/> runs inside a transaction
/// (it opens one when there is none), so outbox rows are written after the entities and before the commit.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs the work in an explicit transaction (inside the EF execution strategy, so a transient failure re-runs
    /// the whole delegate with an empty change tracker). Committed only when the result succeeds.
    /// </summary>
    Task<TResult> InTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken = default)
        where TResult : Result;
}
