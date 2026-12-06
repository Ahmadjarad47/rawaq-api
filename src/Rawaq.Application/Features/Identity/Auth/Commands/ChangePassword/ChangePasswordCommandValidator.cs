using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.ChangePassword;

internal sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(c => c.CurrentPassword).NotEmpty().MaximumLength(PasswordPolicy.MaxLength).WithMessage("كلمة السر الحالية مطلوبة.");
        RuleFor(c => c.NewPassword).NotEmpty().MaximumLength(PasswordPolicy.MaxLength).WithMessage("كلمة السر الجديدة مطلوبة.");
    }
}
