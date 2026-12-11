using Rawaq.Domain.Common;

namespace Rawaq.Domain.Aftersales;

/// <summary>Door unit errors (spec 19 section 4). The rule number is on each one.</summary>
public static class DoorUnitErrors
{
    /// <summary>R5: an unknown public token, an inactive unit, an unknown id: the same answer.</summary>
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
}
