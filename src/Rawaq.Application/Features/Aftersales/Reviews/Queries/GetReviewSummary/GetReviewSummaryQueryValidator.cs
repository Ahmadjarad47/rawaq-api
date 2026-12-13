using FluentValidation;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewSummary;

internal sealed class GetReviewSummaryQueryValidator : AbstractValidator<GetReviewSummaryQuery>
{
    public GetReviewSummaryQueryValidator() =>
        RuleFor(q => q).Must(q => q.From is null || q.To is null || q.From <= q.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
}
