using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.StartMfaSetup;

internal sealed class StartMfaSetupCommandValidator : AbstractValidator<StartMfaSetupCommand>
{
    public StartMfaSetupCommandValidator()
    {
        RuleFor(c => c.Password).NotEmpty().MaximumLength(PasswordPolicy.MaxLength).WithMessage("كلمة السر مطلوبة.");
        RuleFor(c => c.Code).MaximumLength(RecoveryCodes.MaxInputLength).WithMessage("رمز التحقق غير صحيح.");
    }
}
