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

        int CountOf(QuoteStatus status) => groups.Where(g => g.Status == status).Sum(g => g.N);
        var open = groups.Where(g => g.Status is QuoteStatus.New or QuoteStatus.Contacted).Sum(g => g.Value);
        return new QuoteCountsResponse(
            groups.Sum(g => g.N), CountOf(QuoteStatus.New), CountOf(QuoteStatus.Contacted), CountOf(QuoteStatus.Converted), CountOf(QuoteStatus.Lost), open);
    }
}
