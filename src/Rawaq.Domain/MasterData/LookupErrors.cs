using Rawaq.Domain.Common;

namespace Rawaq.Domain.MasterData;

/// <summary>One source of usage and how many records it holds (the <c>usage</c> member of an <c>InUse</c> problem).</summary>
public sealed record UsageEntry(string Source, int N);

/// <summary>Lookup errors (spec 02 section 4).</summary>
public static class LookupErrors
{
    public static readonly Error NotFound = Error.NotFound("Lookup.NotFound", "العنصر غير موجود.");

    public static readonly Error KindInvalid = Error.Validation("Lookup.KindInvalid", "نوع القائمة غير معروف.");

    /// <summary>R1.</summary>
    public static readonly Error NameRequired = Error.Validation("Lookup.NameRequired", "الاسم العربي مطلوب (حتى 80 حرفاً).");

    /// <summary>R1.</summary>
    public static readonly Error NameInvalid = Error.Validation("Lookup.NameInvalid", "الاسم الإنجليزي يجب ألا يتجاوز 80 حرفاً.");

    /// <summary>R1.</summary>
    public static readonly Error CodeInvalid = Error.Validation(
        "Lookup.CodeInvalid", "الرمز يبدأ بحرف أو رقم لاتيني ويحتوي حروفاً لاتينية وأرقاماً وشرطات فقط (حتى 40 حرفاً).");

    /// <summary>R2.</summary>
    public static readonly Error CodeTaken = Error.Conflict("Lookup.CodeTaken", "يوجد عنصر بهذا الرمز في نفس القائمة.");

    /// <summary>R3.</summary>
    public static readonly Error CodeImmutable = Error.Failure("Lookup.CodeImmutable", "رمز العنصر ونوعه لا يتغيران بعد الإنشاء.");

    public static readonly Error OrderInvalid = Error.Validation("Lookup.OrderInvalid", "الترتيب رقم صفر أو أكبر.");

    /// <summary>R4.</summary>
    public static readonly Error MaterialInvalid = Error.Validation("Lookup.MaterialInvalid", "مادة النوع إما PVC أو WPVC.");

    /// <summary>R4.</summary>
    public static readonly Error ShapeInvalid = Error.Validation("Lookup.ShapeInvalid", "شكل العائلة يجب أن يكون من الأشكال الثمانية المعروفة.");

    /// <summary>Part 19: the warranty months of a door family are 0 to 120.</summary>
    public static readonly Error WarrantyInvalid = Error.Validation("Lookup.WarrantyInvalid", "مدة ضمان العائلة من 0 إلى 120 شهراً.");

    /// <summary>R4.</summary>
    public static readonly Error HexInvalid = Error.Validation("Lookup.HexInvalid", "اللون يجب أن يكون بصيغة #RRGGBB.");

    /// <summary>R4.</summary>
    public static readonly Error PriceInvalid = Error.Validation("Lookup.PriceInvalid", "سعر الإكسسوار رقم صفر أو أكبر (حتى 3 خانات عشرية).");

    /// <summary>R4.</summary>
    public static readonly Error AccKindInvalid = Error.Validation(
        "Lookup.AccKindInvalid", "نوع الإكسسوار: handle أو lock أو hinges أو frame أو glass أو other.");

    /// <summary>R4.</summary>
    public static readonly Error CategoryInvalid = Error.Validation("Lookup.CategoryInvalid", "فئة العيب مطلوبة لبند الفحص.");

    /// <summary>R4.</summary>
    public static readonly Error IconInvalid = Error.Validation("Lookup.IconInvalid", "الأيقونة حتى 30 حرفاً والوصف حتى 300 حرف.");

    /// <summary>R5.</summary>
    public static readonly Error UnknownReference = Error.Failure(
        "Lookup.UnknownReference", "فئة العيب أو نوع الباب المشار إليه غير موجود.");

    /// <summary>R7.</summary>
    public static readonly Error LastActive = Error.Failure(
        "Lookup.LastActive", "هذا آخر عنصر فعّال في القائمة. لا يمكن تعطيله أو حذفه لأن المنتجات تحتاج عنصراً فعّالاً واحداً على الأقل.");

    public static readonly Error ReorderInvalid = Error.Validation(
        "Lookup.ReorderInvalid", "قائمة الترتيب فيها معرّف غير موجود أو من نوع آخر.");

    /// <summary>R6. The usage is listed per source so the screen can say where it is used.</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("Lookup.InUse", "العنصر مستعمل في سجلات أخرى فلا يمكن حذفه. عطّله بدل الحذف.")
            .WithExtension("usage", usage);
}
