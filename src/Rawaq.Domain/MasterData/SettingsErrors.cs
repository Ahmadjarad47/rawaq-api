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

    /// <summary>R1 (part 12). Rules: <c>efficiency</c>, <c>setup</c>, <c>wait</c>, <c>rework</c>, <c>delivery</c>, <c>bigOrderDoors</c>, <c>bigOrderDelivery</c>, <c>minLead</c>, <c>supplierLead</c>.</summary>
    public static Error PlanningInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.PlanningInvalid", "بيانات التخطيط غير صحيحة: الكفاءة 50 إلى 100، إعادة التصنيع 0 إلى 50، الانتظار 0 إلى 240 ساعة، التجهيز 0 إلى 1440 دقيقة، التوصيل 0 إلى 30 يوماً (وللطلبات الكبيرة ليس أقل منه)، الحد الأدنى 0 إلى 120، مدة التوريد 0 إلى 365.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R21 (part 18). Rules: <c>dailyTasksHour</c> (0 to 23), <c>customerMessageLang</c> (ar or en).</summary>
    public static Error MessagingInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.MessagingInvalid", "إعدادات التنبيهات غير صحيحة: ساعة المهام من 0 إلى 23، ولغة رسائل العملاء ar أو en.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R15 (part 23). Rules: <c>min</c> (0 to 90, two decimals at most), <c>lookback</c> (1 to 365 days).</summary>
    public static Error MarginInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.MarginInvalid", "إعدادات الهامش غير صحيحة: الحد الأدنى من 0 إلى 90 (منزلتان عشريتان)، وأيام النظر للخلف من 1 إلى 365.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R4 (part 19). Rules: <c>warrantyDefaultMonths</c> (0 to 120), <c>maintenanceIntervalMonths</c> (0 to 60, 0 is off).</summary>
    public static Error AftersalesInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.AftersalesInvalid", "إعدادات ما بعد البيع غير صحيحة: مدة الضمان الافتراضية من 0 إلى 120 شهراً، وفترة الصيانة من 0 إلى 60 شهراً (0 يوقف التذكير).")
            .WithExtension("failedRules", failedRules);

    /// <summary>R10 (part 13). Rules: <c>name</c> (Arabic and English, 2 to 120), <c>address</c> (300), <c>crNo</c> (40), <c>note</c> (500).</summary>
    public static Error CompanyInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.CompanyInvalid", "بيانات الشركة غير صحيحة: الاسم بالعربية والإنجليزية من 2 إلى 120 حرفاً، والعنوان حتى 300، والسجل التجاري حتى 40، والملاحظة حتى 500.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R16 (part 22). Rules: <c>quoteValidDays</c> (1 to 90), <c>quoteFollowupDays</c> (1 to 30), <c>quoteExpiringDays</c> (0 to 14), <c>quoteReminderMax</c> (0 to 5).</summary>
    public static Error QuotesInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.QuotesInvalid", "إعدادات العروض غير صحيحة: الصلاحية من 1 إلى 90 يوماً، والمتابعة من 1 إلى 30، والتنبيه قبل الانتهاء من 0 إلى 14، والتذكيرات من 0 إلى 5.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R15 (part 25). Rules: <c>delayDays</c> (0 to 14), <c>linkValidDays</c> (7 to 180), <c>googleReviewUrl</c> (https, up to 300).</summary>
    public static Error ReviewsInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.ReviewsInvalid", "إعدادات التقييمات غير صحيحة: التأخير من 0 إلى 14 يوماً، وصلاحية الرابط من 7 إلى 180 يوماً، ورابط Google يبدأ بـ https:// وحتى 300 حرف.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R13 (part 24). Rules: <c>delivery</c> and <c>installation</c> (each 0 to 999.999, three decimals).</summary>
    public static Error CommissionInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.CommissionInvalid", "أسعار العمولة غير صحيحة: كل سعر من 0 إلى 999.999 (ثلاث منازل عشرية)، و0 يعني بدون عمولة.")
            .WithExtension("failedRules", failedRules);

    /// <summary>Part 15. Rules: <c>publicPhotoLimit</c> (0 to 10).</summary>
    public static Error FilesInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Settings.FilesInvalid", "إعدادات المرفقات غير صحيحة: عدد الصور من الصفحة العامة من 0 إلى 10.")
            .WithExtension("failedRules", failedRules);
}
