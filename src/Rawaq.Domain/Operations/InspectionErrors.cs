using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Inspection errors (spec 08 section 4). The rule number is on each one.</summary>
public static class InspectionErrors
{
    public static readonly Error NotFound = Error.NotFound("Inspection.NotFound", "الفحص غير موجود.");

    /// <summary>R8.</summary>
    public static readonly Error OrderNotFound = Error.Failure("Inspection.OrderNotFound", "الطلب المرتبط بالفحص غير موجود.");

    /// <summary>R8.</summary>
    public static readonly Error OrderNotInQuality = Error.Conflict("Inspection.OrderNotInQuality", "الفحص لطلب فعّال في مرحلة فحص الجودة فقط.");

    /// <summary>R9.</summary>
    public static readonly Error NoResults = Error.Validation("Inspection.NoResults", "أضف نتيجة بند فحص واحدة على الأقل.");

    /// <summary>R9.</summary>
    public static readonly Error UnknownItem = Error.Validation("Inspection.UnknownItem", "أحد بنود الفحص غير موجود في قائمة الفحص.");

    /// <summary>R9.</summary>
    public static readonly Error DuplicateItem = Error.Validation("Inspection.DuplicateItem", "بند الفحص مكرر في النتائج.");

    public static readonly Error InspectorInvalid = Error.Validation("Inspection.InspectorInvalid", "اسم المفتش مطلوب (حتى 80 حرفاً).");

    public static readonly Error NotesInvalid = Error.Validation("Inspection.NotesInvalid", "ملاحظات الفحص حتى 500 حرف وملاحظة كل بند حتى 200.");

    public static readonly Error DateInvalid = Error.Validation("Inspection.DateInvalid", "تاريخ الفحص مطلوب ولا يتجاوز اليوم.");

    public static readonly Error OutcomeInvalid = Error.Validation("Inspection.OutcomeInvalid", "النتيجة: pass أو rework أو reject.");
}
