using Rawaq.Domain.Common;

namespace Rawaq.Domain.Crm;

/// <summary>Activity log errors.</summary>
public static class ActivityErrors
{
    public static readonly Error NotFound = Error.NotFound("Activity.NotFound", "سطر النشاط غير موجود (ربما حُذف بحسب مدة الاحتفاظ).");

    public static readonly Error KindInvalid = Error.Validation("Activity.KindInvalid", "نوع النشاط غير معروف.");
}
