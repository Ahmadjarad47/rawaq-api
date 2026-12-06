using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>Session management errors.</summary>
public static class SessionErrors
{
    public static readonly Error NotFound = Error.NotFound("Session.NotFound", "الجلسة غير موجودة أو انتهت.");

    /// <summary>R20.</summary>
    public static readonly Error CannotRevokeCurrent = Error.Failure(
        "Session.CannotRevokeCurrent", "لا يمكنك إلغاء جلستك الحالية من هنا. استخدم تسجيل الخروج.");
}
