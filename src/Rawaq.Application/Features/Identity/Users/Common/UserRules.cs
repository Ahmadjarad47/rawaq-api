using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>Input rules shared by the create and update commands (shape only; business rules stay in the domain and handlers).</summary>
internal static class UserRules
{
    private const string ColorPattern = "^#[0-9A-Fa-f]{6}$";

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(User.NameMaxLength).WithMessage("الاسم مطلوب (حتى 100 حرف).");

    public static IRuleBuilderOptions<T, string?> OptionalName<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(User.NameMaxLength).WithMessage("الاسم الإنجليزي يجب ألا يتجاوز 100 حرف.");

    public static IRuleBuilderOptions<T, string> EmailAddress<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(EmailRules.MaxLength).WithMessage("البريد الإلكتروني مطلوب.");

    public static IRuleBuilderOptions<T, string?> Phone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(User.PhoneMaxLength).WithMessage("رقم الهاتف يجب ألا يتجاوز 30 حرفاً.");

    public static IRuleBuilderOptions<T, string?> Department<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(User.DepartmentMaxLength).WithMessage("القسم يجب ألا يتجاوز 60 حرفاً.");

    public static IRuleBuilderOptions<T, string?> JobTitle<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(User.JobTitleMaxLength).WithMessage("المسمى الوظيفي يجب ألا يتجاوز 80 حرفاً.");

    public static IRuleBuilderOptions<T, string?> Notes<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(User.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 500 حرف.");

    public static IRuleBuilderOptions<T, string?> AvatarColor<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(c => string.IsNullOrEmpty(c) || System.Text.RegularExpressions.Regex.IsMatch(c, ColorPattern)).WithMessage("اللون يجب أن يكون بصيغة #RRGGBB.");
}
