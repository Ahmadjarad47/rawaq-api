using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Infrastructure.Persistence.Outbox;

namespace Rawaq.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Writes one <c>change</c> outbox row per (topic, id) of a save, in the same transaction, after the entities are saved
/// (so the version in the event is the new <c>xmin</c>) and before the commit. Needs the context's transaction, which
/// <see cref="ApplicationDbContext"/> guarantees for every save.
/// </summary>
public sealed class OutboxInterceptor(
    ChangeMapRegistry registry,
    IUserContext user,
    IClock clock,
    OutboxSignal signal) : SaveChangesInterceptor
{
    private List<EntityChange> _saving = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _saving = eventData.Context is { } context ? ChangeCollector.Collect(context, registry) : [];
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
        throw new NotSupportedException("Use SaveChangesAsync: every save runs in a transaction that writes the outbox.");

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        var changes = _saving;
        _saving = [];
        if (eventData.Context is { } context && changes.Count > 0)
        {
            var now = clock.UtcNow;
            var messages = ChangeCollector.Collapse(changes)
                .Select(c => (OutboxTypes.Change, new ChangeNotification(c.Topic, c.Id, c.Action, c.Version, now, user.UserId)))
                .ToList();
            await OutboxWriter.WriteAsync(context, signal, messages, now, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _saving = [];
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }
}
