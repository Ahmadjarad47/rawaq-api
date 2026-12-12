using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewById;

internal sealed class GetReviewByIdQueryHandler(IApplicationDbContext db, IPublicSiteLinks links) : IQueryHandler<GetReviewByIdQuery, ReviewResponse>
{
    public async ValueTask<Result<ReviewResponse>> Handle(GetReviewByIdQuery query, CancellationToken cancellationToken)
    {
        var review = await ReviewReader.LoadAsync(db, links, query.Id, cancellationToken);
        return review is null ? ReviewErrors.NotFound : review;
    }
}
