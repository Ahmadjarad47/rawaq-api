using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Rawaq.Infrastructure.Persistence.Interceptors;

/// <summary>
/// A side effect of a save that must only happen once the change is committed (cache invalidation, a live signal).
/// Inside a transaction the work is handed to the context, which runs it after the commit and drops it on rollback;
/// without one (a context used outside the unit of work) it runs right after the save.
/// The interceptor is scoped (one per DbContext), so its pending list is never shared between requests.
/// </summary>
public abstract class AfterCommitInterceptor<TWork> : SaveChangesInterceptor
{
    private List<TWork> _saving = [];

    /// <summary>What this save will have to do, read from the change tracker before it is saved.</summary>
    protected abstract IEnumerable<TWork> Collect(DbContext context);

    protected abstract Task RunAsync(DbContext context, IReadOnlyList<TWork> work, CancellationToken cancellationToken);

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        _saving = eventData.Context is { } context ? [.. Collect(context)] : [];
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _saving = eventData.Context is { } context ? [.. Collect(context)] : [];
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await DispatchAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _saving = [];

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _saving = [];
        return Task.CompletedTask;
    }

    private async Task DispatchAsync(DbContext? context, CancellationToken cancellationToken)
    {
        var work = _saving;
        _saving = [];
        if (context is null || work.Count == 0)
        {
            return;
        }

        if (context.Database.CurrentTransaction is not null && context is IAfterCommitScope scope)
        {
            // The change is committed when this runs, so a request cancelled by then must not stop the work.
            scope.RunAfterCommit(() => RunAsync(context, work, CancellationToken.None));
            return;
        }

        await RunAsync(context, work, cancellationToken);
    }
}
