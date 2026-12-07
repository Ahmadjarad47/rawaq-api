using FluentValidation;

namespace Rawaq.Application.Features.Sales.Orders.Commands.ChangeOrderStage;

internal sealed class ChangeOrderStageCommandValidator : AbstractValidator<ChangeOrderStageCommand>
{
    public ChangeOrderStageCommandValidator() =>
        RuleFor(c => c.Stage).Must(v => v is >= 0 and <= 5).WithMessage("المرحلة من 0 إلى 5.");
}
