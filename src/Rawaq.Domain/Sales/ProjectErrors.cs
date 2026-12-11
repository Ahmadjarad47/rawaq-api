using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Sales;

/// <summary>Contract project errors (spec 20 section 4). The rule number is on each one.</summary>
public static class ProjectErrors
{
    public static readonly Error NotFound = Error.NotFound("Project.NotFound", "المشروع غير موجود.");

    /// <summary>R1. Rules: <c>name</c>, <c>site</c>, <c>notes</c>, <c>retentionPercent</c>, <c>retentionMonths</c>, <c>customer</c>.</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Project.Invalid", "اسم المشروع من 2 إلى 120 حرفاً، والموقع من 2 إلى 200، ونسبة الحجز من 0 إلى 20، ومدة الحجز من 0 إلى 36 شهراً، والملاحظات حتى 500 حرف.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R2.</summary>
    public static readonly Error CustomerNotFound = Error.Failure("Project.CustomerNotFound", "العميل غير موجود.");

    /// <summary>R2.</summary>
    public static readonly Error CustomerInactive = Error.Failure("Project.CustomerInactive", "العميل غير نشط. اختر عميلاً نشطاً.");

    /// <summary>R5.</summary>
    public static readonly Error Closed = Error.Conflict("Project.Closed", "المشروع مغلق فلا تُضاف عليه طلبات. أعد فتحه أولاً.");

    /// <summary>R7.</summary>
    public static readonly Error HasOrders = Error.Conflict("Project.HasOrders", "للمشروع طلبات فلا يمكن تغيير عميله.");

    /// <summary>R8.</summary>
    public static readonly Error RetentionReleased = Error.Conflict("Project.RetentionReleased", "المحتجزات انفكّت فلا تُعدَّل نسبة الحجز.");

    /// <summary>R9.</summary>
    public static readonly Error NotActive = Error.Conflict("Project.NotActive", "المشروع ليس نشطاً فلا يُسلَّم.");

    /// <summary>R9.</summary>
    public static readonly Error HandoverInFuture = Error.Validation("Project.HandoverInFuture", "تاريخ التسليم لا يكون في المستقبل.");

    /// <summary>R12.</summary>
    public static readonly Error NotHandedOver = Error.Conflict("Project.NotHandedOver", "المشروع لم يُسلَّم بعد فلا تُفكّ محتجزاته.");

    /// <summary>R12.</summary>
    public static readonly Error RetentionAlreadyReleased = Error.Conflict("Project.RetentionAlreadyReleased", "المحتجزات انفكّت من قبل.");

    /// <summary>R12. <c>dueOn</c> is the date the retention falls due.</summary>
    public static Error RetentionNotDue(DateOnly dueOn) =>
        Error.Conflict("Project.RetentionNotDue", $"لم يحن موعد استحقاق المحتجزات ({dueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}). أرسل early=true لفكّها مبكراً.")
            .WithExtension("dueOn", dueOn);

    /// <summary>R12.</summary>
    public static readonly Error ReleaseInFuture = Error.Validation("Project.ReleaseInFuture", "تاريخ فك المحتجزات لا يكون في المستقبل.");

    /// <summary>R13. <c>reasons</c>: <c>retention</c>, <c>orders</c>, <c>due</c>.</summary>
    public static Error CannotClose(IReadOnlyList<string> reasons) =>
        Error.Conflict("Project.CannotClose", "لا يُغلق المشروع قبل أن تُفكّ محتجزاته وتكتمل طلباته ويُسدَّد كامل المتبقي.")
            .WithExtension("reasons", reasons);

    /// <summary>R9 and R13: closing a project that is not handed over.</summary>
    public static readonly Error NotHandedOverToClose = Error.Conflict("Project.NotHandedOver", "المشروع لم يُسلَّم بعد فلا يُغلق.");

    /// <summary>R14.</summary>
    public static readonly Error NotClosed = Error.Conflict("Project.NotClosed", "المشروع ليس مغلقاً فلا يُعاد فتحه.");

    /// <summary>R15.</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("Project.InUse", "للمشروع طلبات فلا يمكن حذفه.")
            .WithExtension("usage", usage);
}
