using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Notifications.Common;

/// <summary>A notification as the bell shows it. The same shape is the data of the live <c>notification</c> event (with <c>Read</c> false).</summary>
public sealed record NotificationResponse(
    Guid Id, string Kind, string Severity, LocalizedText Title, LocalizedText Body, string? Link, string? SubjectType, Guid? SubjectId, DateTimeOffset CreatedAt, bool Read)
{
    public static NotificationResponse From(Notification n, bool read) =>
        new(n.Id, n.Kind, n.Severity, new LocalizedText(n.TitleAr, n.TitleEn), new LocalizedText(n.BodyAr, n.BodyEn), n.Link, n.SubjectType, n.SubjectId, n.CreatedAt, read);
}
