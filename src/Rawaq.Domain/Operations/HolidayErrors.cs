using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Public holiday errors (spec 16 R12).</summary>
public static class HolidayErrors
{
    public static readonly Error NotFound = Error.NotFound("Holiday.NotFound", "العطلة غير موجودة.");

    public static readonly Error DateInvalid = Error.Validation("Holiday.DateInvalid", "تاريخ العطلة مطلوب.");

    public static readonly Error NameInvalid = Error.Validation("Holiday.NameInvalid", "اسم العطلة مطلوب (حتى 80 حرفاً) والاسم الإنجليزي حتى 80.");

    public static readonly Error Duplicate = Error.Conflict("Holiday.Duplicate", "يوجد عطلة مسجّلة في هذا اليوم.");
}
