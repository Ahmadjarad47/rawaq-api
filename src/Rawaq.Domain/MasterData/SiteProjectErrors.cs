using Rawaq.Domain.Common;

namespace Rawaq.Domain.MasterData;

/// <summary>Public-site project errors (spec 02 section 4).</summary>
public static class SiteProjectErrors
{
    public static readonly Error NotFound = Error.NotFound("SiteProject.NotFound", "المشروع غير موجود.");

    public static readonly Error NameRequired = Error.Validation("SiteProject.NameRequired", "اسم المشروع بالعربي والإنجليزي مطلوب (حتى 120 حرفاً).");

    public static readonly Error CityRequired = Error.Validation("SiteProject.CityRequired", "اسم المدينة بالعربي والإنجليزي مطلوب (حتى 120 حرفاً).");

    public static readonly Error DoorsInvalid = Error.Validation("SiteProject.DoorsInvalid", "عدد الأبواب رقم أكبر من صفر.");

    public static readonly Error YearInvalid = Error.Validation("SiteProject.YearInvalid", "السنة بين 2000 و2100.");

    public static readonly Error OrderInvalid = Error.Validation("SiteProject.OrderInvalid", "الترتيب رقم صفر أو أكبر.");

    /// <summary>R11.</summary>
    public static readonly Error UnknownReference = Error.Failure(
        "SiteProject.UnknownReference", "القطاع أو العائلة أو اللون غير موجود في القوائم.");

    /// <summary>R11.</summary>
    public static readonly Error InactiveReference = Error.Failure(
        "SiteProject.InactiveReference", "القطاع أو العائلة أو اللون معطّل. اختر عنصراً فعّالاً.");
}
