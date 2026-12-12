using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.UpdateQuoteFollowUp;

internal sealed class UpdateQuoteFollowUpCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<UpdateQuoteFollowUpCommand, QuoteResponse>
{
    public async ValueTask<Result<QuoteResponse>> Handle(UpdateQuoteFollowUpCommand command, CancellationToken cancellationToken)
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

        var today = clock.Today;
        var updated = quote.UpdateFollowUp(today, KuwaitDays.DateOf(quote.CreatedAt), command.FollowUpSet, command.FollowUpAt, command.ValidUntilSet, command.ValidUntil);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await QuoteResponses.BuildAsync(db, quote, today, cancellationToken);
    }
}
