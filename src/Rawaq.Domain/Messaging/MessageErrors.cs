using Rawaq.Domain.Common;

namespace Rawaq.Domain.Messaging;

/// <summary>Outbound message and template errors (spec 18 section 4).</summary>
public static class MessageErrors
{
    public static readonly Error NotFound = Error.NotFound("Message.NotFound", "الرسالة غير موجودة.");

    /// <summary>R10 (422).</summary>
    public static readonly Error InvalidPhone = Error.Failure("Message.InvalidPhone", "رقم الهاتف غير صالح: 8 إلى 15 رقماً (الرقم الكويتي من 8 أرقام).");

    /// <summary>E-mail was asked for but cannot be used (422): SMTP is off, the recipient has no address, or the template has no subject.</summary>
    public static readonly Error EmailUnavailable = Error.Failure("Message.EmailUnavailable", "تعذّر الإرسال بالإيميل: تأكد أن قناة الإيميل مفعّلة وأن للعميل بريداً إلكترونياً.");

    /// <summary>R9.</summary>
    public static readonly Error TemplateInactive = Error.Conflict("Message.TemplateInactive", "قالب الرسالة معطّل.");

    /// <summary>R8 (422).</summary>
    public static readonly Error TooLong = Error.Failure("Message.TooLong", "نص الرسالة بعد التعبئة أطول من 1000 حرف.");

    /// <summary>R13.</summary>
    public static readonly Error InvalidTransition = Error.Conflict("Message.InvalidTransition", "لا يمكن نقل الرسالة من حالتها الحالية إلى هذه الحالة.");

    /// <summary>R14: neither the subject's permission, nor <c>customers.edit</c>, nor the one who queued it.</summary>
    public static readonly Error Forbidden = Error.Forbidden("Message.Forbidden", "ليس لديك صلاحية على هذه الرسالة.");

    public static readonly Error TemplateNotFound = Error.NotFound("MessageTemplate.NotFound", "قالب الرسالة غير موجود.");

    public static readonly Error CustomerNotFound = Error.Failure("Message.CustomerNotFound", "العميل غير موجود.");

    public static readonly Error RecipientRequired = Error.Validation("Message.RecipientRequired", "حدّد العميل أو اسم المستلم ورقمه.");

    /// <summary>R7. Rules: <c>bodyAr</c>, <c>bodyEn</c>, <c>emailSubject</c>, <c>whatsappTemplateName</c>, <c>unknownVariable:{name}</c>.</summary>
    public static Error TemplateInvalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("MessageTemplate.Invalid", "نص القالب غير صالح: العربي والإنجليزي من 1 إلى 1000 حرف، ولا متغيرات خارج قائمة القالب.")
            .WithExtension("failedRules", failedRules);
}
