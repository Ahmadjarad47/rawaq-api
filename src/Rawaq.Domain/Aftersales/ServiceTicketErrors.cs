using Rawaq.Domain.Common;

namespace Rawaq.Domain.Aftersales;

/// <summary>Service ticket errors (spec 19 section 4). The rule number is on each one.</summary>
public static class ServiceTicketErrors
{
    public static readonly Error NotFound = Error.NotFound("ServiceTicket.NotFound", "طلب الصيانة غير موجود.");

    /// <summary>R7. Rules: <c>name</c>, <c>phone</c>, <c>description</c>.</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("ServiceTicket.Invalid", "الاسم من 2 إلى 80 حرفاً، والهاتف 7 أرقام على الأقل، ووصف المشكلة من 10 إلى 1000 حرف.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R10.</summary>
    public static readonly Error ChargeInWarranty = Error.Conflict("ServiceTicket.ChargeInWarranty", "لا يُسجَّل مبلغ على زيارة ضمن الضمان.");

    /// <summary>R10: the amount itself is wrong (negative, more than three decimals or too large).</summary>
    public static readonly Error ChargeInvalid = Error.Validation("ServiceTicket.ChargeInvalid", "المبلغ يجب أن يكون صفراً أو أكثر بثلاث خانات عشرية على الأكثر.");

    /// <summary>R11.</summary>
    public static readonly Error InvalidTransition = Error.Conflict("ServiceTicket.InvalidTransition", "لا يمكن الانتقال إلى هذه الحالة من الحالة الحالية لطلب الصيانة.");

    /// <summary>R12. Rules: <c>visitDate</c> (not before today, a working day), <c>visitWindow</c> (am or pm), <c>teamId</c>.</summary>
    public static Error ScheduleInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("ServiceTicket.ScheduleInvalid", "موعد الزيارة من اليوم فصاعداً وفي يوم عمل، والفترة am أو pm، والفريق مطلوب.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R12.</summary>
    public static readonly Error TeamInactive = Error.Conflict("Team.Inactive", "الفريق معطّل. اختر فريقاً فعّالاً.");

    /// <summary>R13.</summary>
    public static readonly Error ResolutionRequired = Error.Validation("ServiceTicket.ResolutionRequired", "اكتب ما تم في الزيارة (أو سبب الإغلاق) من 3 إلى 500 حرف.");

    /// <summary>R14.</summary>
    public static readonly Error OrderNotInstalled = Error.Conflict("ServiceTicket.OrderNotInstalled", "الطلب ملغى أو لم يُركَّب بعد.");

    /// <summary>R14: the order does not exist.</summary>
    public static readonly Error OrderNotFound = Error.Failure("ServiceTicket.OrderNotFound", "الطلب غير موجود.");

    /// <summary>One live ticket per door: the door already has an open or scheduled ticket (<c>ticketNo</c> says which).</summary>
    public static Error AlreadyOpen(string ticketNo) =>
        Error.Conflict("ServiceTicket.AlreadyOpen", "لهذا الباب طلب صيانة قائم. عدّله أو أنهِه قبل فتح طلب جديد.").WithExtension("ticketNo", ticketNo);

    /// <summary>R15.</summary>
    public static readonly Error NotDeletable = Error.Conflict("ServiceTicket.NotDeletable", "يُحذف الطلب المفتوح أو الملغى الذي لا زيارة له فقط.");

    /// <summary>A final ticket (done, closed, cancelled) is not edited.</summary>
    public static readonly Error NotEditable = Error.Conflict("ServiceTicket.NotEditable", "طلب الصيانة المنتهي لا يُعدَّل.");
}
