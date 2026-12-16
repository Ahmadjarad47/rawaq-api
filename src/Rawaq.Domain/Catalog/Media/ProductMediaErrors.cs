using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog.Media;

/// <summary>Product media errors (spec 28 section 4). The rule number is on each one.</summary>
public static class ProductMediaErrors
{
    /// <summary>R2. <c>allowed</c> lists the accepted types of the kind.</summary>
    public static Error TypeNotAllowed(IReadOnlyList<string> allowed) =>
        Error.Validation("Media.TypeNotAllowed", "نوع الملف غير مسموح. المسموح: صور JPEG أو PNG أو WebP، ومجسّم ثلاثي الأبعاد بصيغة GLB (صور SVG وHEIC وملفات glTF النصية غير مدعومة).")
            .WithExtension("allowed", allowed);

    /// <summary>R3. <c>maxBytes</c> is the limit of the kind.</summary>
    public static Error TooLarge(long maxBytes) =>
        Error.Validation("Media.TooLarge", $"حجم الملف أكبر من المسموح ({maxBytes / (1024 * 1024)} ميغابايت).")
            .WithExtension("maxBytes", maxBytes);

    /// <summary>R3.</summary>
    public static readonly Error Empty = Error.Validation("Media.Empty", "الملف فارغ.");

    /// <summary>R5: the photo does not decode, or it is above 60 megapixels.</summary>
    public static readonly Error Unreadable = Error.Validation("Media.Unreadable", "تعذّرت قراءة الصورة: قد تكون تالفة أو أكبر من 60 ميغابكسل.");

    /// <summary>R5. <c>minSide</c> is the shortest allowed longest side in pixels.</summary>
    public static Error TooSmall(int minSide) =>
        Error.Validation("Media.TooSmall", $"الصورة صغيرة: يجب ألا يقل أطول ضلع فيها عن {minSide} بكسل.")
            .WithExtension("minSide", minSide);

    /// <summary>
    /// R6 and section 2.1. Rules: <c>kind</c>, <c>color</c>, <c>isCover</c>, <c>sortOrder</c>, <c>altAr</c>, <c>altEn</c>, <c>tintMaterial</c>, <c>hash</c>, <c>originalName</c>, <c>size</c>,
    /// <c>width</c>, <c>height</c>, <c>triangles</c>, <c>textureCount</c>.
    /// </summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Media.Invalid", "بيانات الوسيط غير صحيحة: اللون والغلاف للصور فقط، ومادة التلوين للمجسّم فقط (حتى 64 حرفاً)، والنص البديل حتى 150 حرفاً.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R8: the order must list every live media id of the product exactly once.</summary>
    public static readonly Error OrderMismatch = Error.Validation(
        "Media.OrderMismatch", "الترتيب يجب أن يحتوي كل صور المنتج ومجسّمه الحالية مرة واحدة بدون نقص أو زيادة. حدّث الصفحة وأعد المحاولة.");

    /// <summary>R9. <c>reason</c> says which check of the GLB failed.</summary>
    public static Error ModelInvalid(string reason) =>
        Error.Validation("Media.ModelInvalid", "ملف المجسّم غير صالح أو يتجاوز الحدود المسموحة (500,000 مثلث، 5,000 عقدة، 64 مادة، صور حتى 4096 بكسل، وكل الملفات داخل GLB).")
            .WithExtension("reason", reason);

    /// <summary>R6: the colour is not one of the product's current colours.</summary>
    public static readonly Error ColorNotOnProduct = Error.Failure("Media.ColorNotOnProduct", "اللون المختار ليس من ألوان هذا المنتج.");

    /// <summary>R4. <c>limit</c> is the number of live photos allowed.</summary>
    public static Error LimitReached(int limit) =>
        Error.Conflict("Media.LimitReached", $"وصلت صور المنتج إلى الحد الأقصى ({limit}). احذف صورة قديمة أولاً.")
            .WithExtension("limit", limit);

    /// <summary>R7: another request made a different photo the cover at the same time.</summary>
    public static readonly Error CoverConflict = Error.Conflict("Media.CoverConflict", "تم تعيين صورة غلاف أخرى لهذا المنتج في نفس الوقت. حدّث الصفحة وأعد المحاولة.");

    /// <summary>R11, R12, R12b, R13: an unknown or deleted media row, a wrong hash, an inactive product or no cover.</summary>
    public static readonly Error NotFound = Error.NotFound("Media.NotFound", "الوسيط غير موجود.");
}
