using FluentValidation;
using Rawaq.Application.Features.Aftersales.Reviews.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviews;

internal sealed class GetReviewsQueryValidator : AbstractValidator<GetReviewsQuery>
{
    public GetReviewsQueryValidator()
    {
        RuleFor(q => q.Filter.Status)
            .Must(v => string.IsNullOrEmpty(v) || ReviewFilter.Statuses.Contains(v)).WithMessage("الحالة: pending أو requested أو submitted أو approved أو hidden أو all.");
        RuleFor(q => q.Filter.Rating)
            .Must(v => v is null or (>= 1 and <= 5)).WithMessage("النجوم من 1 إلى 5.");
        RuleFor(q => q.Filter)
            .Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
    }
}
