// The calls below are translated to SQL (ILIKE / LIKE), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuotes;

internal sealed class GetQuotesQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetQuotesQuery, PagedList<QuoteListItem>>
{
    public async ValueTask<Result<PagedList<QuoteListItem>>> Handle(GetQuotesQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;

        Task<PagedList<QuoteListItem>> Load(CancellationToken token) => PagedList<QuoteListItem>.CreateAsync(
            Sorted(Filtered(db.Quotes.AsNoTracking(), filter), filter.Sort).Select(q => new QuoteListItem(
                q.Id, q.No, q.CustomerName, q.Phone, q.City, q.Source, q.DoorCount, q.Total, q.Eta, q.Status, q.CreatedAt, q.OrderId, q.SurveyId,
                db.Surveys.Where(s => s.Id == q.SurveyId).Select(s => s.No).FirstOrDefault(), q.Version)),
            request,
            token);

        if (SearchPattern.IsUsable(filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "sales",
            "quotes:list",
            ("status", filter.Status),
            ("source", filter.Source),
            ("from", filter.From),
            ("to", filter.To),
            ("sort", filter.Sort),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["quotes"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private static IQueryable<Quote> Filtered(IQueryable<Quote> quotes, QuoteFilter filter)
    {
        if (filter.Status is { Length: > 0 } status and not "all")
        {
            var wanted = Enum.Parse<QuoteStatus>(status, ignoreCase: true);
            quotes = quotes.Where(q => q.Status == wanted);
        }

        if (!string.IsNullOrEmpty(filter.Source))
        {
            var source = Enum.Parse<QuoteSource>(filter.Source, ignoreCase: true);
            quotes = quotes.Where(q => q.Source == source);
        }

        if (filter.From is { } from)
        {
            var start = KuwaitDays.StartOf(from);
            quotes = quotes.Where(q => q.CreatedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = KuwaitDays.EndOf(to);
            quotes = quotes.Where(q => q.CreatedAt < end);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            var text = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            if (SearchPattern.PhoneContains(filter.Q) is { } digits)
            {
                quotes = quotes.Where(q =>
                    EF.Functions.Like(q.No.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(q.CustomerName.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(q, "PhoneDigits"), digits, SearchPattern.EscapeCharacter));
            }
            else
            {
                quotes = quotes.Where(q =>
                    EF.Functions.Like(q.No.ToLower(), text, SearchPattern.EscapeCharacter) || EF.Functions.Like(q.CustomerName.ToLower(), text, SearchPattern.EscapeCharacter));
            }
        }

        return quotes;
    }

    private static IOrderedQueryable<Quote> Sorted(IQueryable<Quote> quotes, string? sort) => sort switch
    {
        "total" => quotes.OrderByDescending(q => q.Total).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
        "eta" => quotes.OrderBy(q => q.Eta == null).ThenBy(q => q.Eta).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
        _ => quotes.OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
    };
}
