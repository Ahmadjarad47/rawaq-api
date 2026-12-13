using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReview;

internal sealed class GetPublicReviewQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetPublicReviewQuery, PublicReviewResponse>
{
    public async ValueTask<Result<PublicReviewResponse>> Handle(GetPublicReviewQuery query, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(query.Token))
        {
            return ReviewErrors.NotFound;
        }

        var token = query.Token;
        var row = await (from r in db.Reviews.AsNoTracking()
                         where r.PublicToken == token && r.Status != ReviewStatus.Pending
                         join o in db.Orders.AsNoTracking() on r.OrderId equals o.Id
                         select new { r.Status, r.ExpiresOn, r.Rating, r.InstalledOn, o.DoorCount }).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return ReviewErrors.NotFound;
        }

        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.CompanyNameAr, s.CompanyNameEn, s.GoogleReviewUrl }).FirstAsync(cancellationToken);
        var submitted = row.Status != ReviewStatus.Requested;
        var expired = !submitted && row.ExpiresOn is { } last && clock.Today > last;
        var state = submitted ? PublicReviewState.Submitted : expired ? PublicReviewState.Expired : PublicReviewState.Open;
        return new PublicReviewResponse(
            state, settings.CompanyNameAr, settings.CompanyNameEn, row.DoorCount, row.InstalledOn, submitted ? row.Rating : null, submitted ? settings.GoogleReviewUrl : null);
    }
}
