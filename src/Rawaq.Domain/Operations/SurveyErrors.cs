using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Site survey errors (spec 21 section 4). The rule number is on each one.</summary>
public static class SurveyErrors
{
    public static readonly Error NotFound = Error.NotFound("Survey.NotFound", "القياس غير موجود.");

    /// <summary>R1. Rules: <c>name</c>, <c>phone</c>, <c>address</c>, <c>city</c>, <c>surveyor</c>, <c>notes</c>, <c>visitDate</c>.</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Survey.Invalid", "الاسم 2 إلى 120 حرفاً، والهاتف 8 أرقام على الأقل، والعنوان 2 إلى 200 حرف، والمدينة والفني حتى 80 حرفاً، والملاحظات حتى 500، وتاريخ الزيارة ضمن سنة من اليوم.")
            .WithExtension("failedRules", failedRules);

    /// <summary>R2.</summary>
    public static readonly Error CustomerNotFound = Error.Failure("Survey.CustomerNotFound", "العميل غير موجود أو غير نشط.");

    /// <summary>R2.</summary>
    public static readonly Error QuoteNotFound = Error.Failure("Survey.QuoteNotFound", "عرض السعر المرتبط بالقياس غير موجود.");

    /// <summary>R3.</summary>
    public static readonly Error TeamNotFound = Error.Failure("Survey.TeamNotFound", "الفريق غير موجود أو غير فعّال.");

    /// <summary>R4: the same client id was used by another user.</summary>
    public static readonly Error ClientIdTaken = Error.Conflict("Survey.ClientIdTaken", "معرّف الجهاز مستعمل من مستخدم آخر.");

    /// <summary>R5 (the domain's own guard; the request shape is refused earlier with a 400 per field). <c>openings</c> lists the 1-based positions.</summary>
    public static Error OpeningInvalid(IReadOnlyList<int> openings) =>
        Error.Validation("Survey.OpeningInvalid", "الغرفة 1 إلى 60 حرفاً، والمقاس 30 إلى 1000 سم، والحيط 5 إلى 80، والكمية 1 إلى 50، والملاحظات حتى 200 حرف، وحتى 100 فتحة.")
            .WithExtension("openings", openings);

    /// <summary>R6.</summary>
    public static readonly Error ProductNotFound = Error.Failure("Survey.ProductNotFound", "أحد المنتجات المقترحة غير موجود.");

    /// <summary>R6.</summary>
    public static readonly Error ColorNotOffered = Error.Failure("Survey.ColorNotOffered", "اللون المطلوب غير متوفر لهذا المنتج.");

    /// <summary>R6.</summary>
    public static readonly Error AccessoryNotAllowed = Error.Failure("Survey.AccessoryNotAllowed", "أحد الإكسسوارات غير متاح لهذا المنتج.");

    /// <summary>R7.</summary>
    public static readonly Error NotEditable = Error.Conflict("Survey.NotEditable", "لا يُعدَّل إلا القياس في حالة المسودة. أعده للمسودة أولاً.");

    /// <summary>R8.</summary>
    public static readonly Error NotDraft = Error.Conflict("Survey.NotDraft", "التقديم من المسودة فقط.");

    /// <summary>R8. The submit needs at least one opening.</summary>
    public static readonly Error NoOpenings = Error.Failure("Survey.NoOpenings", "أضف فتحة واحدة على الأقل قبل التقديم.");

    /// <summary>R8. <c>openings</c> lists the 1-based positions of the openings outside the size limits of the settings.</summary>
    public static Error SizeOutOfRange(IReadOnlyList<int> openings) =>
        Error.Failure("Survey.SizeOutOfRange", "مقاس فتحة أو أكثر خارج حدود المقاسات في الإعدادات. عدّل المقاس أو وسّع الحدود.")
            .WithExtension("openings", openings);

    /// <summary>R9.</summary>
    public static readonly Error NotSubmitted = Error.Conflict("Survey.NotSubmitted", "العملية على القياس المقدَّم فقط.");

    /// <summary>R10. <c>openings</c> lists the 1-based positions of the openings with no active product or no colour.</summary>
    public static Error OpeningIncomplete(IReadOnlyList<int> openings) =>
        Error.Failure("Survey.OpeningIncomplete", "كل فتحة تحتاج منتجاً فعّالاً ولوناً قبل التحويل لعرض سعر.")
            .WithExtension("openings", openings);

    /// <summary>R15.</summary>
    public static readonly Error AlreadyConverted = Error.Conflict("Survey.AlreadyConverted", "القياس محوَّل إلى عرض سعر من قبل.");

    /// <summary>R16.</summary>
    public static readonly Error NotCancellable = Error.Conflict("Survey.NotCancellable", "يُلغى القياس في حالة المسودة أو المقدَّم فقط.");

    /// <summary>R17.</summary>
    public static readonly Error NotDeletable = Error.Conflict("Survey.NotDeletable", "يُحذف القياس في حالة المسودة أو الملغى فقط.");

    /// <summary>R18.</summary>
    public static readonly Error Cancelled = Error.Conflict("Survey.Cancelled", "القياس ملغى فلا تُصدر له ورقة قياس.");
}
