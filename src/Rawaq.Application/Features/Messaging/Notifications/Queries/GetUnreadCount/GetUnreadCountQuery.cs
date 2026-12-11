using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Notifications.Common;

namespace Rawaq.Application.Features.Messaging.Notifications.Queries.GetUnreadCount;

/// <summary>The caller's unread notifications, capped at 99 (the screen writes «99+»). An indexed query, deliberately not cached.</summary>
public sealed record GetUnreadCountQuery : IQuery<UnreadCountResponse>;
