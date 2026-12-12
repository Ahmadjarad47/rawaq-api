using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReviews;

internal sealed class GetPublicReviewsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetPublicReviewsQuery, IReadOnlyList<PublicReviewItem>>
{
    public async ValueTask<Result<IReadOnlyList<PublicReviewItem>>> Handle(GetPublicReviewsQuery query, CancellationToken cancellationToken)
    {
        var rows = db.Reviews.AsNoTracking().Where(r => r.Status == ReviewStatus.Approved);
        if (query.MinRating is { } min)
        {
            rows = rows.Where(r => r.Rating >= min);
        }

        var page = await rows.OrderByDescending(r => r.SubmittedAt).ThenByDescending(r => r.Id).Take(query.Limit)
            .Select(r => new { r.DisplayName, r.Rating, r.Comment, r.City, r.Family, r.SubmittedAt }).ToListAsync(cancellationToken);
        return page
            .Select(r => new PublicReviewItem(r.DisplayName ?? string.Empty, r.Rating ?? 0, r.Comment, r.City, r.Family, KuwaitDays.DateOf(r.SubmittedAt!.Value)))
            .ToList();
    }
}
