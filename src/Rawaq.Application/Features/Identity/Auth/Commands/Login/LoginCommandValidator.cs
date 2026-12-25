using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.Login;

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailRules.MaxLength).WithMessage("البريد الإلكتروني مطلوب.");
        RuleFor(c => c.Password).NotEmpty().MaximumLength(PasswordPolicy.MaxLength).WithMessage("كلمة السر مطلوبة.");
        RuleFor(c => c.Code).MaximumLength(RecoveryCodes.MaxInputLength).WithMessage("رمز التحقق غير صحيح.");
    }
}
