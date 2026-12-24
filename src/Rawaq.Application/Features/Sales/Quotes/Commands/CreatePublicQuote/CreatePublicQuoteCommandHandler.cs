using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.CreatePublicQuote;

internal sealed partial class CreatePublicQuoteCommandHandler(
    IUnitOfWork unitOfWork,
    INumberAllocator numbers,
    QuoteLinePricer pricer,
    IApplicationDbContext db,
    IActivityLog activity,
    IClock clock,
    TrackingMessenger tracking,
    ILogger<CreatePublicQuoteCommandHandler> logger) : ICommandHandler<CreatePublicQuoteCommand, PublicQuoteResponse>
{
    private const decimal ClientTotalTolerance = 0.0005m;
    private const string QuoteScope = "quote";

    public async ValueTask<Result<PublicQuoteResponse>> Handle(CreatePublicQuoteCommand command, CancellationToken cancellationToken)
    {
        var source = command.Source == "contact" ? QuoteSource.Contact : QuoteSource.Configurator;
        var inputs = command.Lines ?? [];
        var draft = new QuoteDraft(command.CustomerName, command.Phone, command.Email, command.City, command.Notes, source, command.Eta);
        if (Quote.Validate(draft, inputs.Count) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var priced = await pricer.PriceAsync(inputs, cancellationToken);
        if (priced.IsFailure)
        {
            return priced.Error;
        }

        var number = await numbers.NextAsync(QuoteScope, 0, cancellationToken);
        var terms = await QuoteSettingsReader.LoadAsync(db, cancellationToken);
        var created = Quote.Create(Quote.FormatNo(number), draft, priced.Value, clock.UtcNow, schedule: QuoteSchedule.For(clock.Today, terms.ValidDays, terms.FollowupDays));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var quote = created.Value;
        if (command.ClientTotal is { } clientTotal && Math.Abs(clientTotal - quote.Total) > ClientTotalTolerance)
        {
            LogClientTotalDiffers(logger, quote.No, clientTotal, quote.Total);
        }

        db.Quotes.Add(quote);
        activity.Write(ActivityKind.Quote, source == QuoteSource.Contact ? ActivityTexts.InquiryReceived(quote.No, quote.CustomerName) : ActivityTexts.QuoteReceived(quote.No, quote.CustomerName), new ActivitySubject("quotes", quote.Id, quote.No));

        // Part 27 addendum: the customer gets the reference number and the tracking link (e-mail when possible), in the same save.
        await tracking.QueueQuoteReceivedAsync(quote, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return quote.ToPublicResponse();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Quote {No}: the browser total {ClientTotal} differs from the server total {ServerTotal} (stale master data in the browser)")]
    private static partial void LogClientTotalDiffers(ILogger logger, string no, decimal clientTotal, decimal serverTotal);
}
