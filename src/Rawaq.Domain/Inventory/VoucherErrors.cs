using Rawaq.Domain.Common;

namespace Rawaq.Domain.Inventory;

/// <summary>Issue voucher errors (spec 07 section 4). The rule number is on each one.</summary>
public static class VoucherErrors
{
    public static readonly Error NotFound = Error.NotFound("Voucher.NotFound", "السند غير موجود.");

    /// <summary>R9.</summary>
    public static readonly Error NoLines = Error.Validation("Voucher.NoLines", "أضف سطراً واحداً على الأقل للسند.");

    /// <summary>R9.</summary>
    public static readonly Error LineInvalid = Error.Validation(
        "Voucher.LineInvalid", "لكل سطر صنف وكمية أكبر من صفر (حتى 3 خانات عشرية).");

    public static readonly Error TooManyLines = Error.Validation("Voucher.TooManyLines", "حد أقصى 100 صنف لكل سند.");

    public static readonly Error NoteInvalid = Error.Validation("Voucher.NoteInvalid", "الملاحظة يجب ألا تتجاوز 200 حرف، واسم المصروف له 120.");

    public static readonly Error DateInvalid = Error.Validation("Voucher.DateInvalid", "تاريخ السند مطلوب.");

    /// <summary>R10.</summary>
    public static readonly Error OrderNotFound = Error.Failure("Voucher.OrderNotFound", "الطلب المرتبط بالسند غير موجود.");

    /// <summary>R10.</summary>
    public static readonly Error OrderNotActive = Error.Failure("Voucher.OrderNotActive", "الطلب المرتبط بالسند يجب أن يكون قيد الانتظار أو التنفيذ.");

    public static readonly Error ItemNotFound = Error.Failure("Voucher.ItemNotFound", "أحد أصناف السند غير موجود في المخزون.");

    /// <summary>R11.</summary>
    public static readonly Error NotDraft = Error.Conflict("Voucher.NotDraft", "التعديل والحذف والصرف للمسودة فقط.");

    /// <summary>R13.</summary>
    public static readonly Error AlreadyCancelled = Error.Conflict("Voucher.AlreadyCancelled", "السند ملغى مسبقاً.");

    /// <summary>R12. <c>shortages</c> lists every line the stock cannot cover.</summary>
    public static Error Shortage(IReadOnlyList<VoucherShortage> shortages) =>
        Error.Failure("Voucher.Shortage", "رصيد المخزون لا يكفي لصرف السند.").WithExtension("shortages", shortages);
}
