using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Common;

/// <summary>Input rules shared by the create and update commands.</summary>
internal static class RoleRules
{
    private const string ColorPattern = "^#[0-9A-Fa-f]{6}$";

    public static IRuleBuilderOptions<T, string> RoleName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Role.NameMaxLength).WithMessage("اسم الدور مطلوب (حتى 60 حرفاً).");

    public static IRuleBuilderOptions<T, string?> RoleNameEn<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(Role.NameMaxLength).WithMessage("الاسم الإنجليزي يجب ألا يتجاوز 60 حرفاً.");

    public static IRuleBuilderOptions<T, string?> RoleDescription<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(Role.DescriptionMaxLength).WithMessage("الوصف يجب ألا يتجاوز 200 حرف.");

    public static IRuleBuilderOptions<T, string> RoleColor<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(ColorPattern).WithMessage("اللون يجب أن يكون بصيغة #RRGGBB.");

    public static IRuleBuilderOptions<T, IReadOnlyList<string>> RolePermissions<T>(this IRuleBuilder<T, IReadOnlyList<string>> rule) =>
        rule.NotNull().WithMessage("قائمة الصلاحيات مطلوبة.")
            .Must(list => list.All(Permissions.IsKnown)).WithMessage("قائمة الصلاحيات فيها مفتاح غير معروف.");
}
