using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>Sign-in and token errors (spec 01 section 4).</summary>
public static class AuthErrors
{
    /// <summary>R1. Unknown, archived or wrong password all look the same.</summary>
    public static readonly Error InvalidCredentials = Error.Unauthorized(
        "Auth.InvalidCredentials", "البريد الإلكتروني أو كلمة السر غير صحيحة.");

    /// <summary>R2/R4.</summary>
    public static readonly Error AccountLocked = Error.Forbidden(
        "Auth.AccountLocked", "تم قفل الحساب بعد محاولات دخول خاطئة كثيرة. تواصل مع مدير النظام لفك القفل.");

    /// <summary>R4.</summary>
    public static readonly Error AccountSuspended = Error.Forbidden(
        "Auth.AccountSuspended", "الحساب موقوف. تواصل مع مدير النظام.");

    /// <summary>R16.</summary>
    public static readonly Error PasswordChangeRequired = Error.Forbidden(
        "Auth.PasswordChangeRequired", "يجب تغيير كلمة السر قبل متابعة استخدام النظام.");

    /// <summary>R21.</summary>
    public static readonly Error RefreshInvalid = Error.Unauthorized(
        "Auth.RefreshInvalid", "انتهت الجلسة. سجّل الدخول من جديد.");
}
