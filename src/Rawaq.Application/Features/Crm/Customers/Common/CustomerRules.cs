using FluentValidation;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>Input rules shared by the create and update commands (R1, R2): one Arabic message per field.</summary>
internal static class CustomerRules
{
    public static IRuleBuilderOptions<T, string> CustomerName<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(v => v?.Trim().Length is > 0 and <= Customer.NameMaxLength).WithMessage("اسم العميل مطلوب (حتى 150 حرفاً).");

    public static IRuleBuilderOptions<T, string> CustomerPhone<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(v => CrmRules.IsPhone(v)).WithMessage("رقم الهاتف مطلوب ويحتوي على 7 أرقام على الأقل (حتى 30 حرفاً).");

    public static IRuleBuilderOptions<T, string?> CustomerEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => string.IsNullOrWhiteSpace(v) || CrmRules.IsEmail(v)).WithMessage("صيغة البريد الإلكتروني غير صحيحة.");

    public static IRuleBuilderOptions<T, string> CustomerType<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("نوع العميل مطلوب.");

    public static IRuleBuilderOptions<T, string?> CustomerCity<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => (v?.Trim().Length ?? 0) <= Customer.CityMaxLength).WithMessage("المدينة يجب ألا تتجاوز 80 حرفاً.");

    public static IRuleBuilderOptions<T, string?> CustomerNotes<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => (v?.Trim().Length ?? 0) <= CrmRules.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 2000 حرف.");
}
