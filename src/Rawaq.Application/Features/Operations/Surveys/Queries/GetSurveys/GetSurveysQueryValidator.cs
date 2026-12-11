using FluentValidation;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveys;

internal sealed class GetSurveysQueryValidator : AbstractValidator<GetSurveysQuery>
{
    public GetSurveysQueryValidator()
    {
        RuleFor(q => q.Filter.Status)
            .Must(v => string.IsNullOrEmpty(v) || SurveyFilter.Statuses.Contains(v)).WithMessage("الحالة: draft أو submitted أو converted أو cancelled أو all.");
        RuleFor(q => q.Filter.Sort)
            .Must(v => string.IsNullOrEmpty(v) || SurveyFilter.SortFields.Contains(v)).WithMessage("الفرز: visit أو newest.");
        RuleFor(q => q.Filter)
            .Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
    }
}
