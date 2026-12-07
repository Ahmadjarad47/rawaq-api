using FluentValidation;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.CreateJob;

/// <summary>The shape only (what is required); the rules with their own codes (<c>Job.Weekend</c>, <c>Job.AddressInvalid</c>...) are the domain's.</summary>
internal sealed class CreateJobCommandValidator : AbstractValidator<CreateJobCommand>
{
    public CreateJobCommandValidator()
    {
        RuleFor(c => c.OrderId).Must(v => v is { } id && id != Guid.Empty).WithMessage("الطلب مطلوب.");
        RuleFor(c => c.TeamId).Must(v => v is { } id && id != Guid.Empty).WithMessage("الفريق مطلوب.");
        RuleFor(c => c.Date).NotNull().WithMessage("تاريخ المهمة مطلوب.");
        RuleFor(c => c.Window).NotNull().WithMessage("الفترة مطلوبة: am أو pm.");
    }
}
