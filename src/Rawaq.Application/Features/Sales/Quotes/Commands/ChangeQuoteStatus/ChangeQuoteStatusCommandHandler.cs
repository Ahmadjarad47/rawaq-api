using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.ChangeQuoteStatus;

internal sealed class ChangeQuoteStatusCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<ChangeQuoteStatusCommand, QuoteResponse>
{
    public async ValueTask<Result<QuoteResponse>> Handle(ChangeQuoteStatusCommand command, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.Include(q => q.Lines).ThenInclude(l => l.Accessories).FirstOrDefaultAsync(q => q.Id == command.Id, cancellationToken);
        if (quote is null)
        {
            return QuoteErrors.NotFound;
        }

        if (!quote.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (quote.ChangeStatus(command.Status, clock.UtcNow, out var changed) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var survey = quote.SurveyId is { } surveyId
            ? await db.Surveys.AsNoTracking().Where(s => s.Id == surveyId).Select(s => new QuoteSurveyRef(s.Id, s.No)).FirstOrDefaultAsync(cancellationToken)
            : null;
        return quote.ToResponse(survey: survey);
    }
}
