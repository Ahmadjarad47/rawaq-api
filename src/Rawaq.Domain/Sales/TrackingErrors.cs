using Rawaq.Domain.Common;

namespace Rawaq.Domain.Sales;

/// <summary>Order tracking errors (part 27 section 4). The rule number is on each one.</summary>
public static class TrackingErrors
{
    /// <summary>R2, R11: an unknown, malformed or switched-off link, and a lookup that matches nothing: the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("Tracking.NotFound", "لم نجد طلباً بهذه البيانات.");

    /// <summary>R10. Rules: <c>orderNo</c> (ORD-YYYY-NNNNN), <c>phone</c> (8 digits or more), <c>email</c> (the shape, when one is given).</summary>
    public static Error LookupInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Tracking.LookupInvalid", "أدخل رقم الطلب (ORD-2026-00042) أو المرجع (Q-0042) ورقم الهاتف (8 أرقام على الأقل) وبريداً إلكترونياً صحيحاً.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R18: the link of the order is switched off.</summary>
    public static readonly Error Disabled = Error.Conflict("Tracking.Disabled", "رابط التتبّع موقوف لهذا الطلب. أنشئ رابطاً جديداً أولاً.");

    /// <summary>R18: a cancelled order gets no tracking messages.</summary>
    public static readonly Error OrderCancelled = Error.Conflict("Tracking.OrderCancelled", "الطلب ملغى، لا تُرسل له رسائل تتبّع.");

    /// <summary>R18: the customer has no usable phone.</summary>
    public static readonly Error NoRecipient = Error.Conflict("Tracking.NoRecipient", "لا يوجد هاتف صالح للعميل لإرسال رابط التتبّع.");

    /// <summary>R18: the template of the link message is switched off.</summary>
    public static readonly Error TemplateInactive = Error.Conflict("Tracking.TemplateInactive", "قالب رسالة رابط التتبّع موقوف من شاشة القوالب.");

    /// <summary>R18: the edited template makes the message longer than a message may be (spec 18 R8), 422.</summary>
    public static readonly Error MessageTooLong = Error.Failure("Tracking.MessageTooLong", "نص رسالة رابط التتبّع أطول من المسموح بعد تعديل القالب.");
}
