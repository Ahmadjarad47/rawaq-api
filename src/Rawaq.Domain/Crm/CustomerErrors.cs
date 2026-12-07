using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Crm;

/// <summary>Customer errors (spec 04 section 4).</summary>
public static class CustomerErrors
{
    public static readonly Error NotFound = Error.NotFound("Customer.NotFound", "العميل غير موجود.");

    /// <summary>R1.</summary>
    public static readonly Error NameInvalid = Error.Validation("Customer.NameInvalid", "اسم العميل مطلوب (حتى 150 حرفاً).");

    /// <summary>R1.</summary>
    public static readonly Error PhoneInvalid = Error.Validation("Customer.PhoneInvalid", "رقم الهاتف مطلوب ويحتوي على 7 أرقام على الأقل (حتى 30 حرفاً).");

    /// <summary>R2.</summary>
    public static readonly Error EmailInvalid = Error.Validation("Customer.EmailInvalid", "صيغة البريد الإلكتروني غير صحيحة.");

    public static readonly Error CityInvalid = Error.Validation("Customer.CityInvalid", "المدينة يجب ألا تتجاوز 80 حرفاً.");

    public static readonly Error NotesInvalid = Error.Validation("Customer.NotesInvalid", "الملاحظات يجب ألا تتجاوز 2000 حرف.");

    /// <summary>R3.</summary>
    public static readonly Error TypeUnknown = Error.Failure("Customer.TypeUnknown", "نوع العميل غير موجود في القوائم.");

    /// <summary>R3.</summary>
    public static readonly Error TypeInactive = Error.Failure("Customer.TypeInactive", "نوع العميل معطّل. اختر نوعاً فعّالاً.");

    /// <summary>R4. The usage is listed per source; the message suggests switching the customer off instead.</summary>
    public static Error InUse(IReadOnlyList<UsageEntry> usage) =>
        Error.Conflict("Customer.InUse", "العميل عنده طلبات فلا يمكن حذفه. عطّله (الحالة: غير نشط) بدل الحذف.")
            .WithExtension("usage", usage);
}
