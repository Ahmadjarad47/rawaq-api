using FluentValidation;

namespace Rawaq.Application.Features.Operations.Inspections.Queries.GetInspections;

internal sealed class GetInspectionsQueryValidator : AbstractValidator<GetInspectionsQuery>
{
    public GetInspectionsQueryValidator()
    {
        RuleFor(q => q.Include)
            .Must(v => string.IsNullOrEmpty(v) || v == GetInspectionsQuery.ResultsInclude).WithMessage("include: results فقط.")
            .OverridePropertyName("include");
        RuleFor(q => q.Outcome)
            .Must(v => string.IsNullOrEmpty(v) || GetInspectionsQuery.Outcomes.Contains(v)).WithMessage("النتيجة: pass أو rework أو reject.")
            .OverridePropertyName("outcome");
        RuleFor(q => q)
            .Must(q => q.From is null || q.To is null || q.From <= q.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.")
            .OverridePropertyName("from");
    }
}
