using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Inventory;

/// <summary>Stock item and stock move errors (spec 07 section 4). The rule number is on each one.</summary>
public static class StockItemErrors
{
    public static readonly Error NotFound = Error.NotFound("StockItem.NotFound", "صنف المخزون غير موجود.");

    public static readonly Error NameInvalid = Error.Validation("StockItem.NameInvalid", "اسم الصنف مطلوب (حتى 120 حرفاً).");

    public static readonly Error UnitInvalid = Error.Validation("StockItem.UnitInvalid", "وحدة القياس مطلوبة (حتى 20 حرفاً).");

    public static readonly Error CategoryInvalid = Error.Validation("StockItem.CategoryInvalid", "فئة الصنف مطلوبة.");

    public static readonly Error SupplierInvalid = Error.Validation("StockItem.SupplierInvalid", "اسم المورد يجب ألا يتجاوز 120 حرفاً.");

    public static readonly Error QtyOutOfRange = Error.Validation("StockItem.QtyInvalid", "الكمية من 0 إلى 9,999,999.999 بثلاث خانات عشرية كحد أقصى.");

    public static readonly Error CostInvalid = Error.Validation("StockItem.CostInvalid", "التكلفة من 0 إلى 999,999.999 بثلاث خانات عشرية كحد أقصى.");

    /// <summary>R2 (part 12).</summary>
    public static readonly Error LeadDaysInvalid = Error.Validation("StockItem.LeadDaysInvalid", "مدة التوريد من 0 إلى 365 يوماً.");

    public static readonly Error MaterialKeyInvalid = Error.Validation("StockItem.MaterialKeyInvalid", "مفتاح المادة غير معروف.");

    /// <summary>R1.</summary>
    public static readonly Error QtyNotEditable = Error.Validation(
        "StockItem.QtyNotEditable", "الكمية تتغيّر بحركة مخزون فقط (إدخال أو صرف أو جرد)، لا بتعديل الصنف.");

    /// <summary>R5.</summary>
    public static readonly Error Inactive = Error.Failure("StockItem.Inactive", "الصنف معطّل. فعّله أو اختر صنفاً فعّالاً.");

    public static readonly Error UnknownCategory = Error.Failure("StockItem.UnknownCategory", "فئة المخزون غير موجودة.");

    public static readonly Error InactiveCategory = Error.Failure("StockItem.InactiveCategory", "فئة المخزون معطّلة. اختر فئة فعّالة.");

    /// <summary>R8.</summary>
    public static readonly Error MaterialKeyTaken = Error.Conflict("StockItem.MaterialKeyTaken", "هذا المفتاح مستخدم لصنف آخر.");

    /// <summary>R7. <c>usage</c> lists where the item is used.</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("StockItem.InUse", "الصنف مستخدم ولا يمكن حذفه. عطّله بدلاً من ذلك.").WithExtension("usage", usage);

    /// <summary>The item does not hold the quantity of a strict out (a voucher checks the shortage first, so this is a safety net).</summary>
    public static readonly Error Insufficient = Error.Failure("StockItem.Insufficient", "الكمية المطلوبة أكبر من رصيد الصنف.");

    /// <summary>R2.</summary>
    public static readonly Error MoveQtyInvalid = Error.Validation(
        "StockMove.InvalidQty", "الكمية للإدخال والصرف أكبر من صفر، وللجرد صفر أو أكثر (حتى 3 خانات عشرية، وحتى 9,999,999.999).");

    /// <summary>R2.</summary>
    public static readonly Error MoveDateInvalid = Error.Validation("StockMove.InvalidDate", "تاريخ الحركة مطلوب ولا يتجاوز الغد.");

    public static readonly Error MoveTextInvalid = Error.Validation("StockMove.InvalidText", "المرجع حتى 40 حرفاً والملاحظة حتى 200 حرف.");

    public static readonly Error MoveKindInvalid = Error.Validation("StockMove.InvalidKind", "نوع الحركة: in أو out أو adjust.");

    /// <summary>The balance would pass the column limit.</summary>
    public static readonly Error BalanceTooLarge = Error.Failure("StockMove.BalanceTooLarge", "الرصيد الناتج أكبر من الحد المسموح.");
}
