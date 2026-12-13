using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Operations;

/// <summary>Team errors (spec 08 section 4). The rule number is on each one.</summary>
public static class TeamErrors
{
    public static readonly Error NotFound = Error.NotFound("Team.NotFound", "الفريق غير موجود.");

    public static readonly Error NameInvalid = Error.Validation("Team.NameInvalid", "اسم الفريق مطلوب (حتى 80 حرفاً) والاسم الإنجليزي حتى 80.");

    public static readonly Error KindInvalid = Error.Validation("Team.KindInvalid", "نوع الفريق: delivery أو installation.");

    /// <summary>R13.</summary>
    public static readonly Error NoMembers = Error.Validation("Team.NoMembers", "أضف عضواً واحداً على الأقل للفريق.");

    /// <summary>R13.</summary>
    public static readonly Error MemberInvalid = Error.Validation("Team.MemberInvalid", "اسم كل عضو مطلوب (حتى 80 حرفاً)، حتى 20 عضواً.");

    /// <summary>A team with jobs cannot change kind: its jobs are of the kind it had.</summary>
    public static readonly Error KindLocked = Error.Conflict("Team.KindLocked", "لا يمكن تغيير نوع فريق له مهام.");

    /// <summary>Part 16 R1.</summary>
    public static readonly Error CapacityInvalid = Error.Validation("Team.CapacityInvalid", "طاقة الفريق اليومية من 1 إلى 20 مهمة.");

    /// <summary>Part 16 R4.</summary>
    public static readonly Error UserDuplicate = Error.Validation("Team.UserDuplicate", "المستخدم مربوط بعضو آخر في نفس الفريق.");

    /// <summary>Part 16 R3.</summary>
    public static readonly Error UserNotFound = Error.Failure("Team.UserNotFound", "المستخدم المربوط بالعضو غير موجود.");

    /// <summary>R13. <c>usage</c> lists where the team is used.</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("Team.InUse", "الفريق له مهام ولا يمكن حذفه. عطّله بدلاً من ذلك.").WithExtension("usage", usage);
}
