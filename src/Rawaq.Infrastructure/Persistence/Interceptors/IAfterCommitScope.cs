namespace Rawaq.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Implemented by the DbContext: holds side effects of the running transaction until it commits
/// (see <see cref="AfterCommitInterceptor{TWork}"/>) and drops them on rollback.
/// </summary>
public interface IAfterCommitScope
{
    /// <summary>Queues a side effect; it runs after the commit and is dropped on rollback.</summary>
    void RunAfterCommit(Func<Task> work);

    /// <summary>Hands over the queued side effects and forgets them.</summary>
    IReadOnlyList<Func<Task>> TakeAfterCommit();
}
