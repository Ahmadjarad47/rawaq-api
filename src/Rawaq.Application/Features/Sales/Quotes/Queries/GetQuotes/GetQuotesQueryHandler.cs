// The calls below are translated to SQL (ILIKE / LIKE), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuotes;

internal sealed class GetQuotesQueryHandler(IApplicationDbContext db, ICacheService cache, IClock clock) : IQueryHandler<GetQuotesQuery, PagedList<QuoteListItem>>
{
    public async ValueTask<Result<PagedList<QuoteListItem>>> Handle(GetQuotesQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;
        var today = clock.Today;
        var expiringDays = (await QuoteSettingsReader.LoadAsync(db, cancellationToken)).ExpiringDays;

        Task<PagedList<QuoteListItem>> Load(CancellationToken token) => PagedList<QuoteListItem>.CreateAsync(
            Sorted(Filtered(db.Quotes.AsNoTracking(), filter, today, expiringDays), filter).Select(q => new QuoteListItem(
                q.Id, q.No, q.CustomerName, q.Phone, q.City, q.Source, q.DoorCount, q.Total, q.Eta, q.Status, q.CreatedAt, q.OrderId, q.SurveyId,
                db.Surveys.Where(s => s.Id == q.SurveyId).Select(s => s.No).FirstOrDefault(),
                q.ValidUntil, q.FollowUpAt, q.LastContactAt,
                (q.Status == QuoteStatus.New || q.Status == QuoteStatus.Contacted) && q.Source != QuoteSource.Contact && q.ValidUntil < today,
                q.LostReason, q.RemindersSent, q.Version)),
            request,
            token);

        if (SearchPattern.IsUsable(filter.Q))
        {
            return await Load(cancellationToken);
        }

        // The day is part of the key: "expired", "due" and "expiring" move at midnight (Kuwait); the expiring window is part of it too (a settings change).
        var key = CacheKeys.For(
            "sales",
            "quotes:list",
            ("status", filter.Status),
            ("source", filter.Source),
            ("from", filter.From),
            ("to", filter.To),
            ("sort", filter.Sort),
            ("followUp", filter.FollowUp),
            ("today", today),
            ("expiring", expiringDays),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["quotes", "master-data"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private static IQueryable<Quote> Filtered(IQueryable<Quote> quotes, QuoteFilter filter, DateOnly today, int expiringDays)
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

        if (!string.IsNullOrEmpty(filter.FollowUp))
        {
            var last = today.AddDays(expiringDays);
            quotes = quotes.Where(q => q.Status == QuoteStatus.New || q.Status == QuoteStatus.Contacted);
            quotes = filter.FollowUp switch
            {
                "due" => quotes.Where(q => q.FollowUpAt != null && q.FollowUpAt <= today),
                "expiring" => quotes.Where(q => q.Source != QuoteSource.Contact && q.ValidUntil >= today && q.ValidUntil <= last),
                "expired" => quotes.Where(q => q.Source != QuoteSource.Contact && q.ValidUntil < today),
                _ => quotes.Where(q => q.FollowUpAt == null),
            };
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

    /// <summary>R13: with <c>due</c> the oldest follow-up day comes first, with <c>expiring</c> or <c>expired</c> the oldest end date, unless the caller asked for another sort.</summary>
    private static IOrderedQueryable<Quote> Sorted(IQueryable<Quote> quotes, QuoteFilter filter)
    {
        var plain = string.IsNullOrEmpty(filter.Sort) || filter.Sort == "newest";
        return filter.Sort switch
        {
            "total" => quotes.OrderByDescending(q => q.Total).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            "eta" => quotes.OrderBy(q => q.Eta == null).ThenBy(q => q.Eta).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            _ when plain && filter.FollowUp == "due" => quotes.OrderBy(q => q.FollowUpAt).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            _ when plain && filter.FollowUp is "expiring" or "expired" => quotes.OrderBy(q => q.ValidUntil).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            _ => quotes.OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
        };
    }
}
