using FluentValidation;

namespace Rawaq.Application.Features.Sales.Projects.Commands.HandoverProject;

internal sealed class HandoverProjectCommandValidator : AbstractValidator<HandoverProjectCommand>
{
    public HandoverProjectCommandValidator() => RuleFor(c => c.On).NotNull().WithMessage("تاريخ التسليم مطلوب.");
}
