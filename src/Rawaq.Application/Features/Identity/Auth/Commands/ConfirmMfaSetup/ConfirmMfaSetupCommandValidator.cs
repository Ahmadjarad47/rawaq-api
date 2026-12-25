using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.ConfirmMfaSetup;

internal sealed class ConfirmMfaSetupCommandValidator : AbstractValidator<ConfirmMfaSetupCommand>
{
    public ConfirmMfaSetupCommandValidator()
    {
        RuleFor(c => c.Code).NotEmpty().MaximumLength(RecoveryCodes.MaxInputLength).WithMessage("رمز التحقق مطلوب.");
    }
}
