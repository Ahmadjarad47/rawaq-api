using FluentValidation;

namespace Rawaq.Application.Features.Operations.Tech.Commands.ChangeTechJobStatus;

internal sealed class ChangeTechJobStatusCommandValidator : AbstractValidator<ChangeTechJobStatusCommand>
{
    public ChangeTechJobStatusCommandValidator() =>
        RuleFor(c => c.Status).NotNull().WithMessage("الحالة مطلوبة: planned أو on-the-way أو done أو failed.");
}
