namespace Rawaq.Domain.Messaging;

/// <summary>A user has read a notification (<c>messaging.notification_reads</c>, key: notification and user).</summary>
public sealed class NotificationRead
{
    private NotificationRead()
    {
    }

    public NotificationRead(Guid notificationId, Guid userId, DateTimeOffset readAt)
    {
        NotificationId = notificationId;
        UserId = userId;
        ReadAt = readAt;
    }

    public Guid NotificationId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset ReadAt { get; private set; }
}
