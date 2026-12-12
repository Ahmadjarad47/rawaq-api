using FluentValidation;

namespace Rawaq.Application.Features.Aftersales.Reviews.Commands.ModerateReview;

internal sealed class ModerateReviewCommandValidator : AbstractValidator<ModerateReviewCommand>
{
    public ModerateReviewCommandValidator() => RuleFor(c => c.Action).NotNull().WithMessage("الإجراء: approve أو hide.");
}
