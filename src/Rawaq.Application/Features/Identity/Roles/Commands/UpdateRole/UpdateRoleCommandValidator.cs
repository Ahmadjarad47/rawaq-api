using FluentValidation;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Commands.UpdateRole;

internal sealed class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
        RuleFor(c => c.Name).RoleName();
        RuleFor(c => c.NameEn).RoleNameEn();
        RuleFor(c => c.Description).RoleDescription();
        RuleFor(c => c.Color).RoleColor();
        RuleFor(c => c.Permissions).RolePermissions();
    }
}
