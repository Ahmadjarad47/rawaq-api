using Rawaq.Domain.Common;

namespace Rawaq.Domain.Assistant;

/// <summary>Assistant errors (spec 11 section 4). The rule number is on each one.</summary>
public static class AssistantErrors
{
    /// <summary>R1.</summary>
    public static readonly Error Disabled = Error.Unavailable("Assistant.Disabled", "المساعد الذكي غير مفعّل بعد: لم يُضبط مفتاح Anthropic على الخادم.");

    /// <summary>R2.</summary>
    public static readonly Error ConversationNotFound = Error.NotFound("Assistant.ConversationNotFound", "المحادثة غير موجودة.");

    /// <summary>R4.</summary>
    public static readonly Error Busy = Error.Conflict("Assistant.Busy", "في سؤال لسا عم ينحلّ بهالمحادثة. استنى لحتى يخلص.");

    /// <summary>R5.</summary>
    public static readonly Error ConversationFull = Error.Conflict("Assistant.ConversationFull", "المحادثة طويلة، ابدأ محادثة جديدة.");

    /// <summary>R7.</summary>
    public static readonly Error DailyLimit = Error.TooManyRequests("Assistant.DailyLimit", "وصلت للحد اليومي للأسئلة. جرّب بكرا.");

    public static readonly Error SignedOut = Error.Unauthorized("Auth.Unauthorized", "يجب تسجيل الدخول.");

    public static readonly Error TitleInvalid = Error.Validation("Assistant.TitleInvalid", "عنوان المحادثة حتى 120 حرفاً.");

    /// <summary>R11: the model service failed or did not answer in time (sent as an <c>error</c> event of the stream).</summary>
    public static readonly Error Upstream = Error.Unavailable("Assistant.Upstream", "خدمة الذكاء الاصطناعي ما ردّت هلق. جرّب بعد شوي.");

    /// <summary>R11: the model declined to answer.</summary>
    public static readonly Error Refused = Error.Failure("Assistant.Refused", "المساعد ما قدر يجاوب على هالسؤال. جرّب تصيغه بشكل تاني.");
}
