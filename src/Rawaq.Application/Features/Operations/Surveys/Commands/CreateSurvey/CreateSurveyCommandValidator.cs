using FluentValidation;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.CreateSurvey;

/// <summary>The shape of the openings (R5): at most 100, each valid, one message per field. The header rules are the domain's (R1) after the name, phone and city are filled (R2).</summary>
internal sealed class CreateSurveyCommandValidator : AbstractValidator<CreateSurveyCommand>
{
    public CreateSurveyCommandValidator()
    {
        RuleFor(c => c.VisitDate).NotNull().WithMessage("تاريخ الزيارة مطلوب.");
        RuleFor(c => c.Openings).Must(o => (o?.Count ?? 0) <= Survey.MaxOpenings).WithMessage("حتى 100 فتحة في القياس.");
        RuleForEach(c => c.Openings).NotNull().WithMessage("الفتحة مطلوبة.").SetValidator(new SurveyOpeningInputValidator());
    }
}
