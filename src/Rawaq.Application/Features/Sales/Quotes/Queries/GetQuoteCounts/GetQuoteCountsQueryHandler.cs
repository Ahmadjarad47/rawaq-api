using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteCounts;

internal sealed class GetQuoteCountsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetQuoteCountsQuery, QuoteCountsResponse>
{
    public async ValueTask<Result<QuoteCountsResponse>> Handle(GetQuoteCountsQuery query, CancellationToken cancellationToken)
    {
        var groups = await db.Quotes.AsNoTracking()
            .GroupBy(q => q.Status)
            .Select(g => new { Status = g.Key, N = g.Count(), Value = g.Sum(q => q.Total) })
            .ToListAsync(cancellationToken);

        var today = query.Today;
        var last = today.AddDays((await QuoteSettingsReader.LoadAsync(db, cancellationToken)).ExpiringDays);
        var follow = await db.Quotes.AsNoTracking()
            .Where(q => q.Status == QuoteStatus.New || q.Status == QuoteStatus.Contacted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Due = g.Count(q => q.FollowUpAt != null && q.FollowUpAt <= today),
                Expiring = g.Count(q => q.Source != QuoteSource.Contact && q.ValidUntil >= today && q.ValidUntil <= last),
                Expired = g.Count(q => q.Source != QuoteSource.Contact && q.ValidUntil < today),
            })
            .FirstOrDefaultAsync(cancellationToken);

        int CountOf(QuoteStatus status) => groups.Where(g => g.Status == status).Sum(g => g.N);
        var open = groups.Where(g => g.Status is QuoteStatus.New or QuoteStatus.Contacted).Sum(g => g.Value);
        return new QuoteCountsResponse(
            groups.Sum(g => g.N), CountOf(QuoteStatus.New), CountOf(QuoteStatus.Contacted), CountOf(QuoteStatus.Converted), CountOf(QuoteStatus.Lost), open,
            follow?.Due ?? 0, follow?.Expiring ?? 0, follow?.Expired ?? 0);
    }
}
