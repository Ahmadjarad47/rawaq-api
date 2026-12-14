using Rawaq.Domain.Common;

namespace Rawaq.Domain.Files;

/// <summary>Attachment errors (spec 15 section 4). The rule number is on each one.</summary>
public static class AttachmentErrors
{
    /// <summary>R1, R8, R12. Rules: <c>ownerType</c>, <c>ownerId</c>, <c>kind</c>, <c>caption</c>, <c>signerName</c>, <c>signerRole</c>, <c>image</c>, <c>file</c>.</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Attachment.Invalid", "بيانات المرفق غير صحيحة: تأكد من نوع السجل والملف والوصف (حتى 200 حرف) واسم الموقّع (2 إلى 80 حرفاً) وصفته.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R2: the caller does not hold the permission of the owner (read, edit, or delete for a signature).</summary>
    public static readonly Error Forbidden = Error.Forbidden("Attachment.Forbidden", "لا تملك صلاحية على مرفقات هذا السجل.");

    /// <summary>R3.</summary>
    public static readonly Error OwnerNotFound = Error.NotFound("Attachment.OwnerNotFound", "السجل الذي تريد الإرفاق به غير موجود.");

    /// <summary>R10, R11: an unknown or deleted attachment.</summary>
    public static readonly Error NotFound = Error.NotFound("Attachment.NotFound", "المرفق غير موجود.");

    /// <summary>R10: a PDF has no thumbnail.</summary>
    public static readonly Error NoThumbnail = Error.NotFound("Attachment.NoThumbnail", "لا توجد صورة مصغّرة لهذا المرفق.");

    /// <summary>R4. <c>allowed</c> lists the accepted types.</summary>
    public static Error TypeNotAllowed(IReadOnlyList<string> allowed) =>
        Error.Validation("Attachment.TypeNotAllowed", "نوع الملف غير مسموح. المسموح: صور JPEG أو PNG أو WebP، وملفات PDF للمستندات (صور HEIC غير مدعومة: حوّلها إلى JPEG).")
            .WithExtension("allowed", allowed);

    /// <summary>R5. <c>maxBytes</c> is the limit of the kind.</summary>
    public static Error TooLarge(long maxBytes) =>
        Error.Validation("Attachment.TooLarge", $"حجم الملف أكبر من المسموح ({maxBytes / (1024 * 1024)} ميغابايت).")
            .WithExtension("maxBytes", maxBytes);

    /// <summary>R5.</summary>
    public static readonly Error Empty = Error.Validation("Attachment.Empty", "الملف فارغ.");

    /// <summary>R6, R15, R16. <c>limit</c> is the number of live files allowed.</summary>
    public static Error LimitReached(int limit) =>
        Error.Conflict("Attachment.LimitReached", $"وصلت المرفقات من هذا النوع إلى الحد الأقصى ({limit}). احذف مرفقاً قديماً أولاً.")
            .WithExtension("limit", limit);

    /// <summary>R7: the bytes do not decode as the type they start with, or the image is too big in pixels.</summary>
    public static readonly Error Unreadable = Error.Validation("Attachment.Unreadable", "تعذّرت قراءة الملف: قد يكون تالفاً أو أكبر من 60 ميغابكسل.");

    /// <summary>R12: the pad was (almost) blank.</summary>
    public static readonly Error SignatureEmpty = Error.Validation("Attachment.SignatureEmpty", "التوقيع فارغ. اطلب من الموقّع أن يوقّع داخل المربع.");

    /// <summary>R15: the door has no open or scheduled request to put the photo on.</summary>
    public static readonly Error NoOpenRequest = Error.Conflict("Attachment.NoOpenRequest", "لا يوجد طلب صيانة قائم لهذا الباب. أرسل الطلب أولاً ثم أرفق الصور.");

    /// <summary>R15, R16: the public photo limit of the settings is 0.</summary>
    public static readonly Error PublicUploadsOff = Error.Conflict("Attachment.PublicUploadsOff", "إرفاق الصور من الصفحة العامة متوقف حالياً.");

    /// <summary>R16: photos go on a review that was just submitted (within 24 hours) and not moderated yet.</summary>
    public static readonly Error ReviewClosed = Error.Conflict("Attachment.ReviewClosed", "لا يمكن إرفاق صور بهذا التقييم الآن.");
}
