using FluentValidation;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.UpdateJob;

internal sealed class UpdateJobCommandValidator : AbstractValidator<UpdateJobCommand>
{
    public UpdateJobCommandValidator()
    {
        RuleFor(c => c.TeamId).Must(v => v is { } id && id != Guid.Empty).WithMessage("الفريق مطلوب.");
        RuleFor(c => c.Date).NotNull().WithMessage("تاريخ المهمة مطلوب.");
        RuleFor(c => c.Window).NotNull().WithMessage("الفترة مطلوبة: am أو pm.");
    }
}
