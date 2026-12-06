using FluentValidation;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.SuspendUser;

internal sealed class SuspendUserCommandValidator : AbstractValidator<SuspendUserCommand>
{
    public SuspendUserCommandValidator() =>
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(User.StatusReasonMaxLength).WithMessage("سبب الإيقاف مطلوب (حتى 200 حرف).");
}
