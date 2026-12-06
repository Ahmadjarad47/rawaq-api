using FluentValidation;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Commands.CreateRole;

internal sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(c => c.Name).RoleName();
        RuleFor(c => c.NameEn).RoleNameEn();
        RuleFor(c => c.Description).RoleDescription();
        RuleFor(c => c.Color).RoleColor();
        RuleFor(c => c.Permissions).RolePermissions();
    }
}
