using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Catalog;

/// <summary>Product errors (spec 03 section 4).</summary>
public static class ProductErrors
{
    public static readonly Error NotFound = Error.NotFound("Product.NotFound", "المنتج غير موجود.");

    /// <summary>R1.</summary>
    public static readonly Error NameRequired = Error.Validation("Product.NameRequired", "الاسم العربي والإنجليزي للمنتج مطلوبان (حتى 120 حرفاً).");

    /// <summary>R2.</summary>
    public static readonly Error SizeInvalid = Error.Validation(
        "Product.SizeInvalid", "العرض من 60 إلى 150 سم والارتفاع من 180 إلى 260 سم.");

    /// <summary>R2.</summary>
    public static readonly Error PriceInvalid = Error.Validation("Product.PriceInvalid", "السعر أكبر من صفر ولا يتجاوز 99999.999.");

    /// <summary>R3.</summary>
    public static readonly Error ColorsRequired = Error.Validation(
        "Product.ColorsRequired", "لون واحد على الأقل بدون تكرار.");

    /// <summary>R3.</summary>
    public static readonly Error UnknownColor = Error.Failure("Product.UnknownColor", "أحد الألوان غير موجود في قائمة الألوان.");

    /// <summary>R4.</summary>
    public static readonly Error UnknownReference = Error.Failure("Product.UnknownReference", "نوع الباب أو العائلة غير موجود في القوائم.");

    /// <summary>R4.</summary>
    public static readonly Error InactiveReference = Error.Failure(
        "Product.InactiveReference", "نوع الباب أو العائلة أو اللون المختار معطّل. اختر عنصراً فعّالاً.");

    /// <summary>R5.</summary>
    public static readonly Error SlugInvalid = Error.Validation(
        "Product.SlugInvalid", "رابط المنتج حروف لاتينية صغيرة وأرقام وشرطات بين الكلمات (حتى 80 حرفاً).");

    /// <summary>R5.</summary>
    public static readonly Error SlugTaken = Error.Conflict("Product.SlugTaken", "يوجد منتج بنفس الرابط (slug).");

    public static readonly Error DescriptionInvalid = Error.Validation("Product.DescriptionInvalid", "الوصف حتى 1000 حرف.");

    /// <summary>R6. The usage is listed per source so the screen can say where the product is used.</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("Product.InUse", "المنتج مستعمل في سجلات أخرى فلا يمكن حذفه. عطّله بدل الحذف.")
            .WithExtension("usage", usage);
}
