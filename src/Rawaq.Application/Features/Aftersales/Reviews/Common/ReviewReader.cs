using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>Reads one review as the office sees it (no tracking, so it also sees what the caller just saved in the same transaction).</summary>
internal static class ReviewReader
{
    public static async Task<ReviewResponse?> LoadAsync(IApplicationDbContext db, IPublicSiteLinks links, Guid id, CancellationToken cancellationToken)
    {
        var row = await (from r in db.Reviews.AsNoTracking()
                         where r.Id == id
                         join o in db.Orders.AsNoTracking() on r.OrderId equals o.Id
                         join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                         select new { Review = r, OrderNo = o.No, o.CustomerId, CustomerName = c.Name, c.Phone }).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var r2 = row.Review;
        var teamName = r2.TeamId is { } teamId
            ? await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => t.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        return new ReviewResponse(
            r2.Id, r2.OrderId, row.OrderNo, row.CustomerId, row.CustomerName, r2.TeamId, teamName, r2.Status, r2.InstalledOn, r2.RequestedAt, r2.RequestCount, r2.ExpiresOn, r2.Rating, r2.Comment,
            r2.DisplayName, r2.ConsentPublish, r2.City, r2.Family, r2.SubmittedAt, r2.ModeratedAt, r2.ModerationNote, PhoneNormalizer.ToDigits(row.Phone) is null, links.Review(r2.PublicToken), r2.Version);
    }
}
