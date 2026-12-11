using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Sales;

/// <summary>Order errors (spec 06 section 4). The rule number is on each one.</summary>
public static class OrderErrors
{
    public static readonly Error NotFound = Error.NotFound("Order.NotFound", "الطلب غير موجود.");

    /// <summary>R2.</summary>
    public static readonly Error CustomerRequired = Error.Validation("Order.CustomerRequired", "العميل مطلوب.");

    /// <summary>R2.</summary>
    public static readonly Error SiteInvalid = Error.Validation("Order.SiteInvalid", "الموقع مطلوب (حتى 150 حرفاً).");

    /// <summary>R2.</summary>
    public static readonly Error ItemsInvalid = Error.Validation("Order.ItemsInvalid", "الطلب من بند واحد إلى 100 بند، لكل بند منتج.");

    /// <summary>R2.</summary>
    public static readonly Error QtyInvalid = Error.Validation("Order.QtyInvalid", "الكمية عدد صحيح من 1 إلى 10000.");

    /// <summary>R4.</summary>
    public static readonly Error PriceInvalid = Error.Validation("Order.PriceInvalid", "سعر الوحدة صفر أو أكثر بثلاث خانات عشرية كحد أقصى.");

    /// <summary>R2.</summary>
    public static readonly Error SizeInvalid = Error.Validation("Order.SizeInvalid", "العرض والارتفاع من 1 إلى 1000 سم.");

    /// <summary>R2.</summary>
    public static readonly Error NotesInvalid = Error.Validation("Order.NotesInvalid", "الملاحظات يجب ألا تتجاوز 2000 حرف.");

    /// <summary>R2. The total must fit the money column.</summary>
    public static readonly Error TotalTooLarge = Error.Validation("Order.TotalTooLarge", "إجمالي الطلب أكبر من الحد المسموح.");

    /// <summary>R9.</summary>
    public static readonly Error StageInvalid = Error.Validation("Order.StageInvalid", "المرحلة من 0 إلى 5.");

    /// <summary>R3.</summary>
    public static readonly Error CustomerNotFound = Error.Failure("Order.CustomerNotFound", "العميل غير موجود.");

    /// <summary>R3.</summary>
    public static readonly Error CustomerInactive = Error.Failure("Order.CustomerInactive", "العميل غير نشط. اختر عميلاً نشطاً.");

    /// <summary>R4.</summary>
    public static readonly Error ProductNotFound = Error.Failure("Order.ProductNotFound", "أحد منتجات الطلب غير موجود.");

    /// <summary>R4.</summary>
    public static readonly Error ProductInactive = Error.Failure("Order.ProductInactive", "أحد المنتجات الجديدة غير نشط. اختر منتجاً فعّالاً.");

    /// <summary>R4.</summary>
    public static readonly Error ColorNotOffered = Error.Failure("Order.ColorNotOffered", "اللون المطلوب غير متوفر لهذا المنتج.");

    /// <summary>R5.</summary>
    public static readonly Error DueBeforeOrderDate = Error.Failure("Order.DueBeforeOrderDate", "تاريخ التسليم لا يسبق تاريخ الطلب.");

    /// <summary>R6.</summary>
    public static readonly Error ItemNotFound = Error.Failure("Order.ItemNotFound", "أحد البنود المرسلة لا يتبع هذا الطلب.");

    /// <summary>R7 and R9: a cancelled order is not edited and does not move; re-open it first.</summary>
    public static readonly Error Cancelled = Error.Conflict("Order.Cancelled", "الطلب ملغي. أعد فتحه أولاً.");

    /// <summary>R8.</summary>
    public static readonly Error TotalBelowPaid = Error.Failure("Order.TotalBelowPaid", "إجمالي الطلب لا يمكن أن ينزل عن المبلغ المدفوع.");

    /// <summary>R10.</summary>
    public static readonly Error AlreadyCancelled = Error.Conflict("Order.AlreadyCancelled", "الطلب ملغي من قبل.");

    /// <summary>R11.</summary>
    public static readonly Error NotCancelled = Error.Conflict("Order.NotCancelled", "الطلب غير ملغي فلا يُعاد فتحه.");

    /// <summary>R12.</summary>
    public static readonly Error PaymentOnCancelled = Error.Conflict("Order.PaymentOnCancelled", "لا تُضاف دفعة على طلب ملغي.");

    /// <summary>R12.</summary>
    public static readonly Error PaymentAmountInvalid = Error.Validation("Order.PaymentAmountInvalid", "مبلغ الدفعة أكبر من صفر.");

    /// <summary>R12. The detail carries the limit, the problem carries it as <c>max</c>.</summary>
    public static Error PaymentExceedsDue(decimal due) =>
        Error.Failure("Order.PaymentExceedsDue", $"مبلغ الدفعة يتجاوز المتبقي على الطلب ({due.ToString("0.000", CultureInfo.InvariantCulture)} د.ك).")
            .WithExtension("max", due);

    /// <summary>R12.</summary>
    public static readonly Error PaymentInFuture = Error.Failure("Order.PaymentInFuture", "تاريخ الدفعة لا يكون في المستقبل.");

    /// <summary>R12.</summary>
    public static readonly Error PaymentNoteInvalid = Error.Validation("Order.PaymentNoteInvalid", "ملاحظة الدفعة حتى 300 حرف.");

    /// <summary>R13.</summary>
    public static readonly Error PaymentNotFound = Error.NotFound("Order.PaymentNotFound", "الدفعة غير موجودة على هذا الطلب.");

    /// <summary>R15.</summary>
    public static readonly Error HasPayments = Error.Conflict("Order.HasPayments", "على الطلب دفعات فلا يمكن حذفه. احذف الدفعات أولاً أو ألغِ الطلب.");

    /// <summary>Spec 20 R4.</summary>
    public static readonly Error ProjectCustomerMismatch = Error.Failure("Order.ProjectCustomerMismatch", "المشروع يتبع عميلاً آخر. اختر مشروع نفس العميل.");

    /// <summary>Spec 20 R6.</summary>
    public static readonly Error PhaseWithoutProject = Error.Validation("Order.PhaseWithoutProject", "المرحلة تحتاج مشروعاً. اختر المشروع أو احذف المرحلة.");

    /// <summary>Spec 20: the phase is at most 60 characters.</summary>
    public static readonly Error PhaseInvalid = Error.Validation("Order.PhaseInvalid", "المرحلة يجب ألا تتجاوز 60 حرفاً.");

    /// <summary>Spec 20 R4: the project of the order does not exist.</summary>
    public static readonly Error ProjectNotFound = Error.Failure("Order.ProjectNotFound", "المشروع غير موجود.");

    /// <summary>R15. The usage is listed per source (vouchers, inspections, jobs).</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("Order.InUse", "الطلب مرتبط بسجلات أخرى فلا يمكن حذفه. ألغِه بدل الحذف.")
            .WithExtension("usage", usage);
}
