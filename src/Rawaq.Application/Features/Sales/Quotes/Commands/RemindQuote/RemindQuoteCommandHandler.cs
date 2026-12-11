using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Messaging;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.RemindQuote;

internal sealed class RemindQuoteCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, ICustomerMessenger messenger, IActivityLog activity, IClock clock)
    : ICommandHandler<RemindQuoteCommand, RemindQuoteResponse>
{
    public async ValueTask<Result<RemindQuoteResponse>> Handle(RemindQuoteCommand command, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == command.Id, cancellationToken);
        if (quote is null)
        {
            return QuoteErrors.NotFound;
        }

        if (!quote.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var settings = await QuoteSettingsReader.LoadAsync(db, cancellationToken);
        if (quote.CheckCanRemind(settings.ReminderMax) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var phone = await db.AppSettings.AsNoTracking().Select(s => s.ContactPhone).FirstAsync(cancellationToken);
        var vars = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["customerName"] = quote.CustomerName,
            ["quoteNo"] = quote.No,
            ["total"] = quote.Total.ToString("0.000", CultureInfo.InvariantCulture),
            ["doorCount"] = quote.DoorCount.ToString(CultureInfo.InvariantCulture),
            ["validUntil"] = quote.ValidUntil.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["contactPhone"] = phone,
        };
        var result = await messenger.QueueAsync(
            new CustomerMessageDraft(
                QuoteTemplates.Reminder,
                new MessageRecipient(quote.CustomerName, quote.Phone, quote.Email),
                vars,
                command.Lang,
                QuoteResponses.MessageSubject,
                quote.Id,
                $"quote-reminder:{quote.Id}:{quote.RemindersSent + 1}"),
            cancellationToken);
        switch (result.Outcome)
        {
            case QueueOutcome.TemplateInactive:
                return MessageErrors.TemplateInactive;
            case QueueOutcome.TooLong:
                return MessageErrors.TooLong;
            case QueueOutcome.NoRecipient:
                return MessageErrors.InvalidPhone;
        }

        if (result.Outcome == QueueOutcome.Queued)
        {
            quote.RecordReminder(clock.UtcNow);
            activity.Write(ActivityKind.Quote, ActivityTexts.QuoteReminderSent(quote.No), new ActivitySubject("quotes", quote.Id, quote.No));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var message = await db.OutboundMessages.AsNoTracking().Where(m => m.Id == result.MessageId).Select(m => new { m.Status, m.Channel }).FirstAsync(cancellationToken);
        return new RemindQuoteResponse(result.MessageId!.Value, result.Channel!, message.Status, result.WaLink, quote.RemindersSent, quote.Version);
    }
}
