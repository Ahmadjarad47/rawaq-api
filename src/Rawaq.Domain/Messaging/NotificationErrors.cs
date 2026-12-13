using Rawaq.Domain.Common;

namespace Rawaq.Domain.Messaging;

/// <summary>Notification errors (spec 18 section 4).</summary>
public static class NotificationErrors
{
    /// <summary>R4: also when the notification exists but is not shown to this user.</summary>
    public static readonly Error NotFound = Error.NotFound("Notification.NotFound", "التنبيه غير موجود.");
}
