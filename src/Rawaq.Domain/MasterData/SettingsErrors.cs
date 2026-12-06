using Rawaq.Domain.Common;

namespace Rawaq.Domain.MasterData;

/// <summary>Settings document errors (spec 02 section 4). Each one lists the rules that failed in <c>failedRules</c>.</summary>
public static class SettingsErrors
{
    public static readonly Error NotFound = Error.NotFound("Settings.NotFound", "مستند الإعدادات غير موجود.");

    /// <summary>R9. Rules: <c>range</c>, <c>order</c>, <c>preset</c>, <c>count</c>.</summary>
    public static Error SizesInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.SizesInvalid", "المقاسات غير صحيحة: الأدنى أصغر من الأعلى، وكل مقاس جاهز ضمن الحدود (حتى 20 مقاساً).")
            .WithExtension("failedRules", failedRules);

    /// <summary>Rules: <c>phone</c>, <c>whatsapp</c>, <c>email</c>.</summary>
    public static Error ContactInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.ContactInvalid", "بيانات التواصل غير صحيحة: الهاتف 5 إلى 30 حرفاً، والواتساب أرقام فقط (8 إلى 15)، والبريد بصيغة صحيحة.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R10. Rules: <c>days</c>, <c>hours</c>.</summary>
    public static Error ProductionInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.ProductionInvalid", "أيام العمل من 0 إلى 6 بدون تكرار (يوم واحد على الأقل) والساعات من 1 إلى 24.")
            .WithExtension("failedRules", failedRules);
}
