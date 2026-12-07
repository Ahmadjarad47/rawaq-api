using FluentValidation;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.ChangeJobStatus;

internal sealed class ChangeJobStatusCommandValidator : AbstractValidator<ChangeJobStatusCommand>
{
    public ChangeJobStatusCommandValidator() =>
        RuleFor(c => c.Status).NotNull().WithMessage("الحالة مطلوبة: planned أو on-the-way أو done أو failed.");
}
