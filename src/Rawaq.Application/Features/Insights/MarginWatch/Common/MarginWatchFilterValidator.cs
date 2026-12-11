using FluentValidation;

namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>R14: the query-string rules of the margin watch (one Arabic message per parameter, keyed by the parameter name).</summary>
internal abstract class MarginWatchFilterValidator<TQuery> : AbstractValidator<TQuery>
    where TQuery : IMarginWatchFilterQuery
{
    protected MarginWatchFilterValidator()
    {
        RuleFor(q => q.Filter.Kind)
            .Must(MarginWatchKinds.IsKind).WithMessage("النوع: quote أو order.")
            .OverridePropertyName("kind");
        RuleFor(q => q.Filter.MaxMargin)
            .Must(v => v is null or (>= 0 and <= MarginWatchKinds.MaxFilterMargin)).WithMessage("الحد الأعلى للهامش من 0 إلى 90.")
            .OverridePropertyName("maxMargin");
        RuleFor(q => q.Filter.Sort)
            .Must(MarginWatchKinds.IsSort).WithMessage("الفرز: margin أو impact أو date.")
            .OverridePropertyName("sort");
    }
}
