using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Messaging.Notifications.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary><see cref="INotifier"/>: the row goes in with the caller's save, the outbox event right away on the caller's transaction (R1: nothing for a repeated dedupe key).</summary>
internal sealed class Notifier(IApplicationDbContext db, IClock clock, IEventPublisher events) : INotifier
{
    public async Task NotifyAsync(NotificationDraft draft, CancellationToken ct = default)
    {
        if (draft.DedupeKey is { } key
            && (db.Notifications.Local.Any(n => n.DedupeKey == key) || await db.Notifications.AnyAsync(n => n.DedupeKey == key, ct)))
        {
            return;
        }

        var notification = Notification.Create(
            draft.Kind, draft.Severity.ToString().ToLowerInvariant(), draft.Title.Ar, draft.Title.En, draft.Body.Ar, draft.Body.En, draft.Link,
            draft.AudiencePermission, draft.AudienceUserId, draft.SubjectType, draft.SubjectId, draft.DedupeKey, clock.UtcNow);
        db.Notifications.Add(notification);
        await events.PublishNotificationAsync(notification.Id, notification.AudiencePermission, notification.AudienceUserId, NotificationResponse.From(notification, false), ct);
    }
}
