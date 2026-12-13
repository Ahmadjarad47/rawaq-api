using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Delivery and installation job errors (spec 08 section 4). The rule number is on each one.</summary>
public static class JobErrors
{
    public static readonly Error NotFound = Error.NotFound("Job.NotFound", "المهمة غير موجودة.");

    public static readonly Error OrderNotFound = Error.Failure("Job.OrderNotFound", "الطلب المرتبط بالمهمة غير موجود.");

    public static readonly Error TeamNotFound = Error.Failure("Job.TeamNotFound", "الفريق غير موجود.");

    /// <summary>R14.</summary>
    public static readonly Error TeamInactive = Error.Failure("Job.TeamInactive", "الفريق معطّل. اختر فريقاً فعّالاً.");

    /// <summary>R14.</summary>
    public static readonly Error KindMismatch = Error.Validation("Job.KindMismatch", "نوع المهمة يجب أن يطابق نوع الفريق (توصيل أو تركيب).");

    /// <summary>R14. The order is not active or not at the stage a job of this kind is scheduled.</summary>
    public static readonly Error OrderNotReady = Error.Conflict("Job.OrderNotReady", "الطلب غير جاهز للجدولة: التوصيل للطلب في مرحلة جاهز، والتركيب بعد التسليم.");

    /// <summary>R15.</summary>
    public static readonly Error AlreadyScheduled = Error.Conflict("Job.AlreadyScheduled", "للطلب مهمة قائمة من هذا النوع. أفشلها أو عدّلها بدلاً من إنشاء أخرى.");

    /// <summary>R16.</summary>
    public static readonly Error Weekend = Error.Failure("Job.Weekend", "لا مهام يوم الجمعة أو السبت (عطلة نهاية الأسبوع).");

    public static readonly Error DateInvalid = Error.Validation("Job.DateInvalid", "تاريخ المهمة مطلوب.");

    public static readonly Error WindowInvalid = Error.Validation("Job.WindowInvalid", "الفترة: am أو pm.");

    public static readonly Error StatusInvalid = Error.Validation("Job.StatusInvalid", "الحالة: planned أو on-the-way أو done أو failed.");

    public static readonly Error AddressInvalid = Error.Validation("Job.AddressInvalid", "عنوان المهمة مطلوب (حتى 200 حرف).");

    public static readonly Error NotesInvalid = Error.Validation("Job.NotesInvalid", "ملاحظات المهمة حتى 300 حرف.");

    /// <summary>R17.</summary>
    public static readonly Error InvalidTransition = Error.Conflict("Job.InvalidTransition", "لا يمكن الانتقال إلى هذه الحالة من الحالة الحالية للمهمة.");

    /// <summary>R19.</summary>
    public static readonly Error OrderCancelled = Error.Conflict("Job.OrderCancelled", "طلب المهمة ملغى. يمكن فقط إفشال مهمته.");

    /// <summary>R20.</summary>
    public static readonly Error NotEditable = Error.Conflict("Job.NotEditable", "المهمة المنجزة لا تُعدَّل.");

    /// <summary>R20.</summary>
    public static readonly Error NotDeletable = Error.Conflict("Job.NotDeletable", "تُحذف المهمة المخططة أو الفاشلة فقط.");

    /// <summary>R14 (part 15): the settings ask for the customer's signature before a job of this kind is done.</summary>
    public static readonly Error SignatureRequired = Error.Conflict("Job.SignatureRequired", "لا يمكن إنجاز المهمة قبل توقيع العميل على الاستلام.");
}
