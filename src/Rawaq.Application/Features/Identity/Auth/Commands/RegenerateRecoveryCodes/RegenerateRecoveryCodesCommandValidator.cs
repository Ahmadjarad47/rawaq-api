using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.RegenerateRecoveryCodes;

internal sealed class RegenerateRecoveryCodesCommandValidator : AbstractValidator<RegenerateRecoveryCodesCommand>
{
    public RegenerateRecoveryCodesCommandValidator()
    {
        RuleFor(c => c.Password).NotEmpty().MaximumLength(PasswordPolicy.MaxLength).WithMessage("كلمة السر مطلوبة.");
        RuleFor(c => c.Code).NotEmpty().MaximumLength(RecoveryCodes.MaxInputLength).WithMessage("رمز التحقق مطلوب.");
    }
}
