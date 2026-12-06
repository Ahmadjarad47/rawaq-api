using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>Role errors.</summary>
public static class RoleErrors
{
    public static readonly Error NotFound = Error.NotFound("Role.NotFound", "الدور غير موجود.");

    /// <summary>R6.</summary>
    public static readonly Error NameTaken = Error.Conflict("Role.NameTaken", "يوجد دور بهذا الاسم.");

    /// <summary>R7.</summary>
    public static readonly Error SystemRoleLocked = Error.Failure(
        "Role.SystemRoleLocked", "دور النظام لا يُحذف وصلاحياته ثابتة. يمكن تعديل الاسم والوصف واللون فقط.");

    /// <summary>R8.</summary>
    public static readonly Error ReassignRequired = Error.Failure(
        "Role.ReassignRequired", "على هذا الدور أعضاء. اختر دوراً آخر لنقلهم إليه (reassignTo) قبل الحذف.");

    /// <summary>R8. The replacement role is missing or is the role being deleted.</summary>
    public static readonly Error ReassignInvalid = Error.Failure(
        "Role.ReassignInvalid", "الدور البديل غير موجود أو هو نفسه الدور المحذوف.");
}
