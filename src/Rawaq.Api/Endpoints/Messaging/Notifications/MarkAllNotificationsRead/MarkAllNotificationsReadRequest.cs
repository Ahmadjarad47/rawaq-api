namespace Rawaq.Api.Endpoints.Messaging.Notifications.MarkAllNotificationsRead;

/// <summary>Optional: only the notifications created up to <c>before</c> are marked.</summary>
public sealed record MarkAllNotificationsReadRequest(DateTimeOffset? Before);
