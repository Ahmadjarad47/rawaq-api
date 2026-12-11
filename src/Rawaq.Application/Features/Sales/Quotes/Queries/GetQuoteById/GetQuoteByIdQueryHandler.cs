using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteById;

internal sealed class GetQuoteByIdQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetQuoteByIdQuery, QuoteResponse>
{
    public async ValueTask<Result<QuoteResponse>> Handle(GetQuoteByIdQuery query, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.AsNoTracking()
            .Include(q => q.Lines).ThenInclude(l => l.Accessories)
            .FirstOrDefaultAsync(q => q.Id == query.Id, cancellationToken);
        if (quote is null)
        {
            return QuoteErrors.NotFound;
        }

        return await QuoteResponses.BuildAsync(db, quote, clock.Today, cancellationToken);
    }
}
