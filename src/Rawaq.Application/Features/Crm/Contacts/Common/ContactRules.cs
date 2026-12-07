using FluentValidation;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Common;

/// <summary>Input rules shared by the create and update commands (R6): one Arabic message per field.</summary>
internal static class ContactRules
{
    public static IRuleBuilderOptions<T, string> ContactName<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(v => v?.Trim().Length is > 0 and <= Contact.NameMaxLength).WithMessage("الاسم مطلوب (حتى 120 حرفاً).");

    public static IRuleBuilderOptions<T, string> ContactPhone<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(v => CrmRules.IsPhone(v)).WithMessage("رقم الهاتف مطلوب ويحتوي على 7 أرقام على الأقل (حتى 30 حرفاً).");

    public static IRuleBuilderOptions<T, string?> ContactRole<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => (v?.Trim().Length ?? 0) <= Contact.RoleMaxLength).WithMessage("الصفة يجب ألا تتجاوز 80 حرفاً.");

    public static IRuleBuilderOptions<T, string?> ContactCompany<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => (v?.Trim().Length ?? 0) <= Contact.CompanyMaxLength).WithMessage("الشركة يجب ألا تتجاوز 120 حرفاً.");

    public static IRuleBuilderOptions<T, string?> ContactNotes<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => (v?.Trim().Length ?? 0) <= CrmRules.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 2000 حرف.");
}
