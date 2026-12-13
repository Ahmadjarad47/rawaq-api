using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.LogQuoteContact;

internal sealed class LogQuoteContactCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IActivityLog activity, IClock clock)
    : ICommandHandler<LogQuoteContactCommand, QuoteResponse>
{
    public async ValueTask<Result<QuoteResponse>> Handle(LogQuoteContactCommand command, CancellationToken cancellationToken)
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

        var settings = await QuoteSettingsReader.LoadAsync(db, cancellationToken);
        if (quote.LogContact(clock.UtcNow, clock.Today, settings.FollowupDays, command.NextFollowUp, command.Note) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        activity.Write(ActivityKind.Quote, ActivityTexts.QuoteContacted(quote.CustomerName, quote.No, command.Note), new ActivitySubject("quotes", quote.Id, quote.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await QuoteResponses.BuildAsync(db, quote, clock.Today, cancellationToken);
    }
}
