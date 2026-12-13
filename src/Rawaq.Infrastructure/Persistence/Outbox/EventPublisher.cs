using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Infrastructure.Persistence.Outbox;

/// <summary><see cref="IEventPublisher"/>: writes the outbox row right away on the request's transaction (it must be open).</summary>
public sealed class EventPublisher(ApplicationDbContext db, IUserContext user, IClock clock, OutboxSignal signal) : IEventPublisher
{
    public Task PublishActivityAsync(Guid id, object data, CancellationToken cancellationToken = default) =>
        WriteAsync(
            OutboxTypes.Activity,
            new ChangeNotification("activities", id, ChangeActions.Created, 0, clock.UtcNow, user.UserId, Data: data),
            cancellationToken);

    public Task PublishSessionRevokedAsync(Guid userId, Guid? sessionId, CancellationToken cancellationToken = default) =>
        WriteAsync(
            OutboxTypes.SessionRevoked,
            new ChangeNotification(
                "sessions",
                sessionId ?? userId,
                ChangeActions.Deleted,
                0,
                clock.UtcNow,
                user.UserId,
                TargetUserId: userId,
                Data: new { sessionId }),
            cancellationToken);

    public Task PublishNotificationAsync(Guid id, string? permission, Guid? targetUserId, object data, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("IEventPublisher must run inside the business transaction (an ITransactionalCommand).");
        }

        var now = clock.UtcNow;
        var rows = new List<(string Type, ChangeNotification Payload)>();
        if (permission is not null)
        {
            rows.Add((OutboxTypes.Notification, new ChangeNotification("notifications", id, ChangeActions.Created, 0, now, user.UserId, Data: data, Permission: permission)));
        }

        if (targetUserId is not null)
        {
            rows.Add((OutboxTypes.Notification, new ChangeNotification("notifications", id, ChangeActions.Created, 0, now, user.UserId, TargetUserId: targetUserId, Data: data)));
        }

        return OutboxWriter.WriteAsync(db, signal, rows, now, cancellationToken);
    }

    private Task WriteAsync(string type, ChangeNotification notification, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("IEventPublisher must run inside the business transaction (an ITransactionalCommand).");
        }

        return OutboxWriter.WriteAsync(db, signal, [(type, notification)], clock.UtcNow, cancellationToken);
    }
}
