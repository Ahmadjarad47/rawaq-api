using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Station errors (spec 08 section 4). The rule number is on each one.</summary>
public static class StationErrors
{
    public static readonly Error NotFound = Error.NotFound("Station.NotFound", "المحطة غير موجودة.");

    public static readonly Error NameInvalid = Error.Validation("Station.NameInvalid", "اسم المحطة مطلوب (حتى 80 حرفاً) والاسم الإنجليزي حتى 80.");

    public static readonly Error SortOrderInvalid = Error.Validation("Station.SortOrderInvalid", "ترتيب المحطة عدد صحيح من 0 إلى 1000.");

    public static readonly Error KindInvalid = Error.Validation("Station.KindInvalid", "نوع المحطة: cutting أو assembly أو finishing أو packing.");

    /// <summary>R6.</summary>
    public static readonly Error InvalidCapacity = Error.Validation("Station.InvalidCapacity", "طاقة المحطة عدد صحيح من 1 إلى 1000 باب في اليوم.");
}
