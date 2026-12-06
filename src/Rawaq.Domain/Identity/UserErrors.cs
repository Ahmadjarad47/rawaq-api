using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>User account errors.</summary>
public static class UserErrors
{
    public static readonly Error NotFound = Error.NotFound("User.NotFound", "المستخدم غير موجود.");

    /// <summary>R3.</summary>
    public static readonly Error EmailInvalid = Error.Validation("User.EmailInvalid", "صيغة البريد الإلكتروني غير صحيحة.");

    /// <summary>R3.</summary>
    public static readonly Error EmailTaken = Error.Conflict("User.EmailTaken", "البريد الإلكتروني مستخدم لحساب آخر.");

    /// <summary>R9.</summary>
    public static readonly Error LastActiveOwner = Error.Failure(
        "User.LastActiveOwner", "لا يمكن إيقاف أو أرشفة أو تخفيض آخر مالك نشط. يجب أن يبقى مالك نشط واحد على الأقل.");

    /// <summary>R10.</summary>
    public static readonly Error CannotTargetSelf = Error.Failure(
        "User.CannotTargetSelf", "لا يمكنك إيقاف حسابك أو أرشفته أو تغيير دورك بنفسك.");

    /// <summary>R12.</summary>
    public static readonly Error OwnerOverridesNotAllowed = Error.Failure(
        "User.OwnerOverridesNotAllowed", "لا يمكن إضافة استثناءات على مستخدم دوره دور النظام.");

    /// <summary>R13. <c>failedRules</c> lists what the password lacks (length, upper, lower, digit, symbol).</summary>
    public static Error WeakPassword(IReadOnlyList<string> failedRules) =>
        Error.Validation("User.WeakPassword", "كلمة السر لا تحقق الشروط: 8 أحرف على الأقل مع حرف كبير وصغير ورقم ورمز.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R14.</summary>
    public static readonly Error WrongPassword = Error.Validation("User.WrongPassword", "كلمة السر الحالية غير صحيحة.");

    /// <summary>R14.</summary>
    public static readonly Error PasswordReused = Error.Validation(
        "User.PasswordReused", "كلمة السر الجديدة يجب أن تختلف عن الحالية.");

    /// <summary>R17.</summary>
    public static readonly Error NotLocked = Error.Failure("User.NotLocked", "الحساب غير مقفول.");

    /// <summary>R18.</summary>
    public static readonly Error AlreadyActive = Error.Failure("User.AlreadyActive", "الحساب فعّال أصلاً.");
}
