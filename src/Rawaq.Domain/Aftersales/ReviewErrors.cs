using Rawaq.Domain.Common;

namespace Rawaq.Domain.Aftersales;

/// <summary>Review errors (spec 25 section 4). The rule number is on each one.</summary>
public static class ReviewErrors
{
    /// <summary>R4: an unknown token, a review whose link was not sent yet, an unknown id: the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("Review.NotFound", "التقييم غير موجود.");

    /// <summary>R5. Rules: <c>rating</c> (1 to 5), <c>comment</c> (1000), <c>displayName</c> (60).</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Review.Invalid", "التقييم من 1 إلى 5 نجوم، والتعليق حتى 1000 حرف، والاسم حتى 60 حرفاً.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R6, R12.</summary>
    public static readonly Error AlreadySubmitted = Error.Conflict("Review.AlreadySubmitted", "تم إرسال التقييم من قبل.");

    /// <summary>R7: the link is past its last day (410).</summary>
    public static readonly Error Expired = Error.Gone("Review.Expired", "انتهت صلاحية رابط التقييم.");

    /// <summary>R10: only a review whose customer agreed to publish can be approved.</summary>
    public static readonly Error NoConsent = Error.Conflict("Review.NoConsent", "لا يمكن نشر تقييم لم يوافق صاحبه على نشره.");

    /// <summary>R10: approve is for a submitted or hidden review, hide for a submitted or approved one.</summary>
    public static readonly Error InvalidTransition = Error.Conflict("Review.InvalidTransition", "لا يمكن تنفيذ هذا الإجراء على التقييم بحالته الحالية.");

    /// <summary>R10: the internal note is up to 300 characters.</summary>
    public static readonly Error NoteTooLong = Error.Validation("Review.NoteTooLong", "الملاحظة الداخلية حتى 300 حرف.");

    /// <summary>R12: a manual request needs an order that was installed and is not cancelled.</summary>
    public static readonly Error OrderNotInstalled = Error.Conflict("Review.OrderNotInstalled", "لا يمكن طلب تقييم إلا لطلب مركّب وغير ملغى.");

    /// <summary>R12: at most three requests per review.</summary>
    public static readonly Error TooManyRequests = Error.Conflict("Review.TooManyRequests", "وصل طلب التقييم إلى الحد الأقصى (3 رسائل).");

    /// <summary>R12: the customer has no usable phone, so there is nowhere to send the link.</summary>
    public static readonly Error NoRecipient = Error.Conflict("Review.NoRecipient", "لا يوجد هاتف صالح للعميل لإرسال رابط التقييم.");
}
