using FluentValidation;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.UpdateSurvey;

/// <summary>The same shape rules as a create (R5).</summary>
internal sealed class UpdateSurveyCommandValidator : AbstractValidator<UpdateSurveyCommand>
{
    public UpdateSurveyCommandValidator()
    {
        RuleFor(c => c.VisitDate).NotNull().WithMessage("تاريخ الزيارة مطلوب.");
        RuleFor(c => c.Openings).Must(o => (o?.Count ?? 0) <= Survey.MaxOpenings).WithMessage("حتى 100 فتحة في القياس.");
        RuleForEach(c => c.Openings).NotNull().WithMessage("الفتحة مطلوبة.").SetValidator(new SurveyOpeningInputValidator());
    }
}
