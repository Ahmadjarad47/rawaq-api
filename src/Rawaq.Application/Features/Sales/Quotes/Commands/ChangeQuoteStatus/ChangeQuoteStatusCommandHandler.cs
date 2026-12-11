using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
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

        // R5: a loss needs a code of the active lost-reason lookup (checked here because the lookup is not the domain's).
        var reason = command.LostReason?.Trim();
        if (command.Status == QuoteStatus.Lost && quote.IsOpen && !string.IsNullOrEmpty(reason)
            && !await db.Lookups.AsNoTracking().AnyAsync(l => l.Kind == LookupKinds.LostReason && l.Code == reason && l.Active, cancellationToken))
        {
            return QuoteErrors.LostReasonUnknown;
        }

        var settings = await QuoteSettingsReader.LoadAsync(db, cancellationToken);
        var change = new QuoteStatusChange(clock.UtcNow, clock.Today, settings.FollowupDays, reason, command.LostNote);
        if (quote.ChangeStatus(command.Status, change, out var changed) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await QuoteResponses.BuildAsync(db, quote, clock.Today, cancellationToken);
    }
}
