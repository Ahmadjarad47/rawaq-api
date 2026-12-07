using Rawaq.Domain.Common;

namespace Rawaq.Domain.Crm;

/// <summary>Contact book errors (spec 04 section 4).</summary>
public static class ContactErrors
{
    public static readonly Error NotFound = Error.NotFound("Contact.NotFound", "جهة الاتصال غير موجودة.");

    /// <summary>R6.</summary>
    public static readonly Error NameInvalid = Error.Validation("Contact.NameInvalid", "الاسم مطلوب (حتى 120 حرفاً).");

    /// <summary>R6.</summary>
    public static readonly Error PhoneInvalid = Error.Validation("Contact.PhoneInvalid", "رقم الهاتف مطلوب ويحتوي على 7 أرقام على الأقل (حتى 30 حرفاً).");

    public static readonly Error FieldsInvalid = Error.Validation("Contact.FieldsInvalid", "الصفة حتى 80 حرفاً، والشركة حتى 120، والملاحظات حتى 2000.");
}
