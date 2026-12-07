using Rawaq.Domain.Common;

namespace Rawaq.Domain.Inventory;

/// <summary>Purchase order errors (spec 07 section 4). The rule number is on each one.</summary>
public static class PurchaseOrderErrors
{
    public static readonly Error NotFound = Error.NotFound("PurchaseOrder.NotFound", "أمر الشراء غير موجود.");

    public static readonly Error SupplierInvalid = Error.Validation("PurchaseOrder.SupplierInvalid", "اسم المورد يجب ألا يتجاوز 120 حرفاً.");

    public static readonly Error DateInvalid = Error.Validation("PurchaseOrder.DateInvalid", "تاريخ الأمر وتاريخ التوريد المتوقع مطلوبان، والمتوقع لا يسبق تاريخ الأمر.");

    public static readonly Error NotesInvalid = Error.Validation("PurchaseOrder.NotesInvalid", "الملاحظات يجب ألا تتجاوز 500 حرف.");

    public static readonly Error TooManyLines = Error.Validation("PurchaseOrder.TooManyLines", "حد أقصى 100 صنف لكل أمر شراء.");

    public static readonly Error LineInvalid = Error.Validation(
        "PurchaseOrder.LineInvalid", "لكل سطر صنف وكمية أكبر من صفر (3 خانات عشرية) وتكلفة وحدة صفر أو أكثر (3 خانات عشرية).");

    public static readonly Error DuplicateItem = Error.Validation("PurchaseOrder.DuplicateItem", "الصنف نفسه مكرر في أكثر من سطر. اجمع الكميات في سطر واحد.");

    public static readonly Error TotalTooLarge = Error.Validation("PurchaseOrder.TotalTooLarge", "إجمالي الأمر أكبر من الحد المسموح.");

    public static readonly Error ItemNotFound = Error.Failure("PurchaseOrder.ItemNotFound", "أحد أصناف الأمر غير موجود في المخزون.");

    /// <summary>R14.</summary>
    public static readonly Error InvalidTransition = Error.Conflict(
        "PurchaseOrder.InvalidTransition", "هذا الانتقال غير مسموح: المسودة تُرسل أو تُلغى، والمُرسل يُستلم أو يُلغى.");

    /// <summary>R15.</summary>
    public static readonly Error SupplierRequired = Error.Failure("PurchaseOrder.SupplierRequired", "المورد مطلوب لإرسال أمر الشراء.");

    /// <summary>R15.</summary>
    public static readonly Error NoLines = Error.Failure("PurchaseOrder.NoLines", "أضف سطراً واحداً على الأقل لإرسال أمر الشراء.");

    /// <summary>R16.</summary>
    public static readonly Error NotEditable = Error.Conflict("PurchaseOrder.NotEditable", "التعديل للمسودة فقط.");

    /// <summary>R16.</summary>
    public static readonly Error NotDeletable = Error.Conflict("PurchaseOrder.NotDeletable", "الحذف للمسودة أو الملغى فقط.");

    /// <summary>R19.</summary>
    public static readonly Error NothingToSuggest = Error.Failure("PurchaseOrder.NothingToSuggest", "لا توجد أصناف تحتاج إعادة طلب الآن.");
}
