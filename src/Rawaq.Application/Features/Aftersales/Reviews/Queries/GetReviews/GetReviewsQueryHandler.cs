// The calls below are translated to SQL (LIKE), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviews;

internal sealed class GetReviewsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetReviewsQuery, PagedList<ReviewListItem>>
{
    public async ValueTask<Result<PagedList<ReviewListItem>>> Handle(GetReviewsQuery query, CancellationToken cancellationToken)
    {
        var filter = query.Filter;
        var rows = from r in db.Reviews.AsNoTracking()
                   join o in db.Orders.AsNoTracking() on r.OrderId equals o.Id
                   join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                   select new { r, o, c };

        if (filter.Status is { Length: > 0 } status and not "all")
        {
            var wanted = Enum.Parse<ReviewStatus>(status, ignoreCase: true);
            rows = rows.Where(x => x.r.Status == wanted);
        }

        if (filter.Rating is { } rating)
        {
            rows = rows.Where(x => x.r.Rating == rating);
        }

        if (filter.TeamId is { } teamId)
        {
            rows = rows.Where(x => x.r.TeamId == teamId);
        }

        if (filter.From is { } from)
        {
            var start = KuwaitDays.StartOf(from);
            rows = rows.Where(x => x.r.SubmittedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = KuwaitDays.EndOf(to);
            rows = rows.Where(x => x.r.SubmittedAt < end);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            var text = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            var byName = SearchPattern.Contains(ArabicSearch.Normalize(filter.Q));
            rows = rows.Where(x =>
                EF.Functions.Like(x.o.No.ToLower(), text, SearchPattern.EscapeCharacter)
                || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                || (x.r.DisplayName != null && EF.Functions.Like(x.r.DisplayName.ToLower(), text, SearchPattern.EscapeCharacter))
                || (x.r.Comment != null && EF.Functions.Like(x.r.Comment.ToLower(), text, SearchPattern.EscapeCharacter)));
        }

        var request = new PageRequest(query.Page, query.PageSize);
        var total = await rows.CountAsync(cancellationToken);
        var page = await rows.OrderByDescending(x => x.r.SubmittedAt).ThenByDescending(x => x.r.CreatedAt).ThenByDescending(x => x.r.Id)
            .Skip(request.Skip).Take(request.Take)
            .Select(x => new
            {
                x.r.Id,
                x.r.OrderId,
                OrderNo = x.o.No,
                CustomerName = x.c.Name,
                x.c.Phone,
                TeamName = db.Teams.Where(t => t.Id == x.r.TeamId).Select(t => t.Name).FirstOrDefault(),
                x.r.Status,
                x.r.Rating,
                x.r.Comment,
                x.r.ConsentPublish,
                x.r.RequestedAt,
                x.r.SubmittedAt,
            }).ToListAsync(cancellationToken);

        var items = page.Select(p => new ReviewListItem(
            p.Id, p.OrderId, p.OrderNo, p.CustomerName, p.TeamName, p.Status, p.Rating, p.Comment, p.ConsentPublish, p.RequestedAt, p.SubmittedAt, PhoneNormalizer.ToDigits(p.Phone) is null)).ToList();
        return new PagedList<ReviewListItem>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}
