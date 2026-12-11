using Rawaq.Domain.Common;

namespace Rawaq.Domain.Sales;

/// <summary>Contractor price list errors (spec 20 section 4, R16 to R20).</summary>
public static class ContractorErrors
{
    /// <summary>R19. Rules: <c>discount</c>, <c>retention</c>, <c>days</c>, <c>notes</c>.</summary>
    public static Error TermsInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Contractor.TermsInvalid", "الخصم من 0 إلى 50، والحجز الافتراضي من 0 إلى 20، وأيام الدفع من 0 إلى 180، والملاحظات حتى 300 حرف.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R20.</summary>
    public static readonly Error PriceInvalid = Error.Validation(
        "Contractor.PriceInvalid", "السعر الثابت أكبر من صفر وحتى 99999.999 بثلاث خانات عشرية، والقائمة حتى 500 سطر بدون تكرار منتج.");

    /// <summary>R20.</summary>
    public static readonly Error ProductNotFound = Error.Failure("Contractor.ProductNotFound", "أحد منتجات القائمة غير موجود.");

    public static readonly Error CustomerNotFound = Error.NotFound("Contractor.CustomerNotFound", "العميل غير موجود.");

    /// <summary>The price check body is empty or longer than 100 lines.</summary>
    public static readonly Error LinesInvalid = Error.Validation("Contractor.LinesInvalid", "سطر واحد على الأقل وحتى 100 سطر، ولكل سطر منتج وعرض وارتفاع وكمية صحيحة.");

    public static readonly Error ProductUnavailable = Error.Failure("Contractor.ProductUnavailable", "أحد المنتجات غير موجود أو غير نشط.");

    public static readonly Error AccessoryNotAllowed = Error.Failure("Contractor.AccessoryNotAllowed", "أحد الإكسسوارات غير متاح لهذا المنتج.");
}
