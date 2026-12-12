using FluentValidation;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReviews;

internal sealed class GetPublicReviewsQueryValidator : AbstractValidator<GetPublicReviewsQuery>
{
    public GetPublicReviewsQueryValidator()
    {
        RuleFor(q => q.Limit).InclusiveBetween(1, GetPublicReviewsQuery.MaxLimit).WithMessage("العدد من 1 إلى 24.");
        RuleFor(q => q.MinRating).Must(v => v is null or (>= 1 and <= 5)).WithMessage("الحد الأدنى للنجوم من 1 إلى 5.");
    }
}
