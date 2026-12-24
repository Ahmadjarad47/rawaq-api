using Rawaq.Domain.Common;

namespace Rawaq.Domain.Sales;

/// <summary>Quote errors (spec 05 section 4).</summary>
public static class QuoteErrors
{
    public static readonly Error NotFound = Error.NotFound("Quote.NotFound", "عرض السعر غير موجود.");

    /// <summary>R1.</summary>
    public static readonly Error CustomerInvalid = Error.Validation(
        "Quote.CustomerInvalid", "الاسم مطلوب (حتى 120 حرفاً)، والهاتف 8 أرقام على الأقل، والإيميل بصيغة صحيحة، والمدينة حتى 80 حرفاً.");

    /// <summary>R2.</summary>
    public static readonly Error LinesForSource = Error.Validation(
        "Quote.LinesForSource", "طلب التواصل بدون أسطر ومعه رسالة، وطلب المصمّم من سطر إلى 10 أسطر.");

    /// <summary>R3.</summary>
    public static readonly Error ProductUnavailable = Error.Failure("Quote.ProductUnavailable", "أحد المنتجات غير موجود أو غير متاح حالياً.");

    /// <summary>R4.</summary>
    public static readonly Error ColorNotOffered = Error.Failure("Quote.ColorNotOffered", "اللون المطلوب غير متوفر لهذا المنتج.");

    /// <summary>R8.</summary>
    public static readonly Error AccessoryNotAllowed = Error.Failure(
        "Quote.AccessoryNotAllowed", "أحد الإكسسوارات غير متاح لهذا المنتج. حدّث الصفحة وأعد المحاولة.");

    /// <summary>R13.</summary>
    public static readonly Error InvalidTransition = Error.Conflict("Quote.InvalidTransition", "لا يمكن نقل عرض السعر إلى هذه الحالة من حالته الحالية.");

    /// <summary>R13.</summary>
    public static readonly Error UseConvert = Error.Failure("Quote.UseConvert", "حالة المحوَّل لا تُضبط يدوياً. حوّل العرض إلى طلب.");

    /// <summary>R14.</summary>
    public static readonly Error AlreadyConverted = Error.Conflict("Quote.AlreadyConverted", "عرض السعر محوَّل إلى طلب من قبل.");

    /// <summary>R14.</summary>
    public static readonly Error NoLines = Error.Failure("Quote.NoLines", "عرض السعر بدون أسطر فلا يمكن تحويله إلى طلب.");

    /// <summary>R15.</summary>
    public static readonly Error ProductMissing = Error.Failure("Quote.ProductMissing", "أحد منتجات العرض لم يعد موجوداً في الكتالوج.");

    /// <summary>R16.</summary>
    public static readonly Error CannotDelete = Error.Conflict("Quote.CannotDelete", "يُحذف فقط العرض الجديد أو الخاسر الذي لم يُحوَّل إلى طلب.");

    /// <summary>Spec 22 R2, R4, R9: a contact, a follow-up change or a reminder on a quote that is converted or lost.</summary>
    public static readonly Error Closed = Error.Conflict("Quote.Closed", "عرض السعر مُغلق (محوَّل أو خاسر) فلا يمكن متابعته.");

    /// <summary>Spec 22 R9: the reminders of one quote reached the limit of the settings.</summary>
    public static readonly Error ReminderLimit = Error.Conflict("Quote.ReminderLimit", "وصل عرض السعر للحد الأقصى من التذكيرات.");

    /// <summary>Spec 22 R9: a contact message has no offer to remind about.</summary>
    public static readonly Error InquiryReminder = Error.Conflict("Quote.InquiryReminder", "هذه رسالة استفسار وليست عرض سعر، فلا يوجد عرض للتذكير به.");

    /// <summary>Spec 22 R5: a loss without a reason.</summary>
    public static readonly Error LostReasonRequired = Error.Validation("Quote.LostReasonRequired", "اختر سبب الخسارة.");

    /// <summary>Spec 22 R5: the reason is not an active <c>lost-reason</c>.</summary>
    public static readonly Error LostReasonUnknown = Error.Failure("Quote.LostReasonUnknown", "سبب الخسارة غير معروف أو غير مفعّل.");

    /// <summary>Spec 22 R3, R4, R5. Rules: <c>nextFollowUp</c>, <c>note</c>, <c>followUpAt</c>, <c>validUntil</c>, <c>lostNote</c>.</summary>
    public static Error FollowUpInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Quote.FollowUpInvalid", "بيانات المتابعة غير صحيحة: الموعد من اليوم حتى 90 يوماً، والصلاحية من يوم الإنشاء حتى 180 يوماً، والملاحظة حتى 300 حرف.")
            .WithExtension("failedRules", failedRules);
}
