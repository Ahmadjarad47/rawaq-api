using Rawaq.Domain.Common;

namespace Rawaq.Domain.Aftersales;

/// <summary>Door unit errors (spec 19 section 4). The rule number is on each one.</summary>
public static class DoorUnitErrors
{
    /// <summary>R5: an unknown public token or an unknown id (an inactive door still has its page, R22).</summary>
    public static readonly Error NotFound = Error.NotFound("DoorUnit.NotFound", "الباب غير موجود.");

    /// <summary>R4: the order of the door is cancelled (the public page still works, but a service request is refused).</summary>
    public static readonly Error OrderCancelled = Error.Conflict("DoorUnit.OrderCancelled", "طلب هذا الباب ملغى ولا يمكن فتح طلب صيانة عليه.");

    /// <summary>R14: the door named in a staff ticket belongs to another order.</summary>
    public static readonly Error NotInOrder = Error.Validation("DoorUnit.NotInOrder", "الباب المختار لا يتبع هذا الطلب.");

    /// <summary>R16. Rules: <c>installedOn</c>, <c>warrantyMonths</c>, <c>nextMaintenanceOn</c>.</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("DoorUnit.Invalid", "تاريخ التركيب لا يتجاوز اليوم، ومدة الضمان من 0 إلى 120 شهراً، وموعد الصيانة لا يسبق التركيب.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R21.</summary>
    public static readonly Error NoneForOrder = Error.Conflict("DoorUnit.NoneForOrder", "لا توجد أبواب مركّبة لهذا الطلب بعد.");

    /// <summary>R5, R14: the door was taken out of service (R22), so no service request or ticket can be opened on it.</summary>
    public static readonly Error Inactive = Error.Conflict("DoorUnit.Inactive", "هذا الباب لم يعد فعّالاً (أُزيل أو استُبدل)، ولا يمكن فتح طلب صيانة عليه.");

    /// <summary>R22: the reason is 3 to 200 characters.</summary>
    public static readonly Error ReasonRequired = Error.Validation("DoorUnit.ReasonRequired", "اكتب سبب إيقاف الباب من 3 إلى 200 حرف.");

    /// <summary>R22.</summary>
    public static readonly Error AlreadyInactive = Error.Conflict("DoorUnit.AlreadyInactive", "هذا الباب موقوف أصلاً.");

    /// <summary>R23.</summary>
    public static readonly Error AlreadyActive = Error.Conflict("DoorUnit.AlreadyActive", "هذا الباب فعّال أصلاً.");

    /// <summary>R22: a live ticket (open or scheduled) has to be finished or cancelled before the door is taken out of service.</summary>
    public static readonly Error HasLiveTicket = Error.Conflict("DoorUnit.HasLiveTicket", "لهذا الباب طلب صيانة قائم. أنهِه أو ألغِه قبل إيقاف الباب.");
}
