namespace Rawaq.Application.Abstractions.Events;

/// <summary>
/// Writes targeted events to the outbox in the caller's transaction (call it inside an <c>ITransactionalCommand</c>);
/// the processor later publishes them to the Redis stream and SSE clients. Entity changes do not need it: the ChangeMap does that.
/// </summary>
public interface IEventPublisher
{
    /// <summary>An <c>activity</c> event (topic <c>activities</c>) carrying <paramref name="data"/>.</summary>
    Task PublishActivityAsync(Guid id, object data, CancellationToken cancellationToken = default);

    /// <summary>A <c>session-revoked</c> event for one user; <paramref name="sessionId"/> null revokes every session.</summary>
    Task PublishSessionRevokedAsync(Guid userId, Guid? sessionId, CancellationToken cancellationToken = default);

    /// <summary>A <c>notification</c> event carrying the whole notification, aimed at the holders of <paramref name="permission"/> and/or one user (one outbox row for each).</summary>
    Task PublishNotificationAsync(Guid id, string? permission, Guid? targetUserId, object data, CancellationToken cancellationToken = default);
}
