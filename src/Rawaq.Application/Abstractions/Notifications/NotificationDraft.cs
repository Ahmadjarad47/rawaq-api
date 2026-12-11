namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>
/// What a part wants to tell the staff. The audience is a permission (everyone holding it when they read) and/or one user; <see cref="Link"/> must start with <c>/admin/</c>;
/// a <see cref="DedupeKey"/> makes the notification idempotent (the same key never adds a second one).
/// </summary>
public sealed record NotificationDraft(
    string Kind,
    NotificationSeverity Severity,
    LocalizedText Title,
    LocalizedText Body,
    string? Link,
    string? AudiencePermission,
    Guid? AudienceUserId,
    string? SubjectType = null,
    Guid? SubjectId = null,
    string? DedupeKey = null);
