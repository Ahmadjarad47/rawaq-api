namespace Rawaq.Application.Features.Messaging.Notifications.Common;

/// <summary>The unread count of the bell, at most 99.</summary>
public sealed record UnreadCountResponse(int Count);
