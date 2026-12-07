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
}
