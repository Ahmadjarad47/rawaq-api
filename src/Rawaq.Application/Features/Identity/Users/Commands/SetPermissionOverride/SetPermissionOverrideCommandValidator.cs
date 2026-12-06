using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetPermissionOverride;

internal sealed class SetPermissionOverrideCommandValidator : AbstractValidator<SetPermissionOverrideCommand>
{
    public SetPermissionOverrideCommandValidator()
    {
        RuleFor(c => c.Permission).Must(Permissions.IsKnown).WithMessage("الصلاحية غير معروفة.");
        RuleFor(c => c.State).IsInEnum().WithMessage("حالة الاستثناء يجب أن تكون inherit أو allow أو deny.");
    }
}
