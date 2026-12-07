using FluentValidation;

namespace Rawaq.Application.Features.Insights.Quality.Queries.GetQuality;

internal sealed class GetQualityQueryValidator : AbstractValidator<GetQualityQuery>
{
    public GetQualityQueryValidator() =>
        RuleFor(q => q.To)
            .Must((q, to) => q.From is null || to is null || q.From <= to).WithMessage("تاريخ البداية بعد تاريخ النهاية.")
            .OverridePropertyName("to");
}
