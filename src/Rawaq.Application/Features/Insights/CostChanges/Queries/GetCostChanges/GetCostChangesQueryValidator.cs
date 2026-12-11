using FluentValidation;

namespace Rawaq.Application.Features.Insights.CostChanges.Queries.GetCostChanges;

internal sealed class GetCostChangesQueryValidator : AbstractValidator<GetCostChangesQuery>
{
    public GetCostChangesQueryValidator() =>
        RuleFor(q => q.To)
            .Must((q, to) => q.From is null || to is null || to >= q.From).WithMessage("تاريخ النهاية قبل تاريخ البداية.")
            .OverridePropertyName("to");
}
