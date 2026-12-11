using Rawaq.Domain.Common;

namespace Rawaq.Domain.Messaging;

/// <summary>Daily task errors (spec 18 R17).</summary>
public static class DailyTaskErrors
{
    public static readonly Error NotFound = Error.NotFound("DailyTask.NotFound", "المهمة اليومية غير موجودة.");

    public static readonly Error Running = Error.Conflict("DailyTask.Running", "المهمة قيد التشغيل الآن.");
}
