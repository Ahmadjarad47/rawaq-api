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

    /// <summary>R23. The password was right; the sign-in is repeated with the code.</summary>
    public static readonly Error MfaRequired = Error.Unauthorized("Auth.MfaRequired", "أدخل رمز التحقق من تطبيق المصادقة.");

    /// <summary>R23.</summary>
    public static readonly Error MfaInvalid = Error.Unauthorized("Auth.MfaInvalid", "رمز التحقق غير صحيح أو سبق استعماله.");

    /// <summary>R23. The same wrong code from a signed-in user (400, so the client does not take it for an ended session).</summary>
    public static readonly Error MfaCodeWrong = Error.Validation("Auth.MfaCodeWrong", "رمز التحقق غير صحيح أو سبق استعماله.");

    /// <summary>R23.</summary>
    public static readonly Error MfaSetupRequired = Error.Forbidden(
        "Auth.MfaSetupRequired", "يجب ربط تطبيق المصادقة قبل متابعة استخدام النظام.");

    /// <summary>R23.</summary>
    public static readonly Error MfaNotStarted = Error.Failure("Auth.MfaNotStarted", "ابدأ ربط تطبيق المصادقة من جديد.");

    /// <summary>R23.</summary>
    public static readonly Error MfaNotEnabled = Error.Failure("Auth.MfaNotEnabled", "التحقق بخطوتين غير مفعّل على حسابك.");

    /// <summary>R23.</summary>
    public static readonly Error MfaMandatory = Error.Failure(
        "Auth.MfaMandatory", "التحقق بخطوتين إجباري لحسابك. يمكنك نقله إلى هاتف آخر لكن لا يمكن إيقافه.");

    /// <summary>R23. A stolen session must not be able to switch it off without the password and a code.</summary>
    public static readonly Error MfaOwnReset = Error.Failure(
        "Auth.MfaOwnReset", "لا يمكنك إعادة ضبط التحقق لحسابك من هنا. استخدم صفحة التحقق بخطوتين الخاصة بك.");

    /// <summary>R21.</summary>
    public static readonly Error RefreshInvalid = Error.Unauthorized(
        "Auth.RefreshInvalid", "انتهت الجلسة. سجّل الدخول من جديد.");
}
