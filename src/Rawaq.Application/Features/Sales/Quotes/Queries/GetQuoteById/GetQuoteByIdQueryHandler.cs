using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteById;

internal sealed class GetQuoteByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetQuoteByIdQuery, QuoteResponse>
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

        var order = quote.OrderId is { } orderId
            ? await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new QuoteOrderRef(o.Id, o.No)).FirstOrDefaultAsync(cancellationToken)
            : null;
        var survey = quote.SurveyId is { } surveyId
            ? await db.Surveys.AsNoTracking().Where(s => s.Id == surveyId).Select(s => new QuoteSurveyRef(s.Id, s.No)).FirstOrDefaultAsync(cancellationToken)
            : null;
        return quote.ToResponse(order, survey);
    }
}
