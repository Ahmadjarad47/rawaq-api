using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.ConvertSurvey;

internal sealed class ConvertSurveyCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    INumberAllocator numbers,
    QuoteLinePricer pricer,
    IMasterDataReader master,
    IActivityLog activity,
    IClock clock) : ICommandHandler<ConvertSurveyCommand, ConvertSurveyResponse>
{
    private const string QuoteScope = "quote";

    public async ValueTask<Result<ConvertSurveyResponse>> Handle(ConvertSurveyCommand command, CancellationToken cancellationToken)
    {
        // Two conversions of one survey run one after the other, so the second one sees it converted (R15).
        await locks.AcquireAsync("survey:" + command.Id, cancellationToken);
        var survey = await db.Surveys.Include(s => s.Openings).FirstOrDefaultAsync(s => s.Id == command.Id, cancellationToken);
        if (survey is null)
        {
            return SurveyErrors.NotFound;
        }

        if (!survey.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (survey.CanConvert() is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        // R10: every opening needs an active product and a colour.
        var productIds = survey.Openings.Where(o => o.ProductId is not null).Select(o => o.ProductId!.Value).Distinct().ToList();
        var active = (await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id) && p.Active).Select(p => p.Id).ToListAsync(cancellationToken)).ToHashSet();
        if (survey.IncompleteOpenings(active) is { Count: > 0 } incomplete)
        {
            return SurveyErrors.OpeningIncomplete(incomplete);
        }

        // R11 and R13: the groups are priced by the same rules as a public request.
        var groups = SurveyGrouping.Group(survey.Openings);
        // Spec 21 R13 (with part 20): a survey of a known customer is priced from the contractor list (a fixed price, the discount, or the catalog price).
        var priced = await pricer.PriceAsync(
            [.. groups.Select(g => new QuoteLineInput(g.ProductId, g.Color, g.Width, g.Height, g.Qty, g.AccessoryCodes))], cancellationToken, survey.CustomerId);
        if (priced.IsFailure)
        {
            return priced.Error;
        }

        // R12: at most 10 lines a quote; a group is never split between two quotes.
        var chunks = SurveyGrouping.Split(groups);
        var now = clock.UtcNow;
        var terms = await QuoteSettingsReader.LoadAsync(db, cancellationToken);
        var schedule = QuoteSchedule.For(clock.Today, terms.ValidDays, terms.FollowupDays);
        var quotes = new List<Quote>(chunks.Count);
        var offset = 0;
        for (var i = 0; i < chunks.Count; i++)
        {
            var lines = priced.Value.GetRange(offset, chunks[i].Count);
            offset += chunks[i].Count;
            var draft = new QuoteDraft(survey.ContactName, survey.Phone, null, survey.City, SurveyQuoteNotes.Build(survey, chunks[i], i + 1, chunks.Count), QuoteSource.Survey, null);
            var number = await numbers.NextAsync(QuoteScope, 0, cancellationToken);
            var made = Quote.Create(Quote.FormatNo(number), draft, lines, now, survey.Id, schedule);
            if (made.IsFailure)
            {
                return made.Error;
            }

            quotes.Add(made.Value);
        }

        if (survey.MarkConverted(now) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        db.Quotes.AddRange(quotes);
        foreach (var quote in quotes)
        {
            activity.Write(ActivityKind.Quote, ActivityTexts.QuoteFromSurvey(quote.No, survey.No), new ActivitySubject("quotes", quote.Id, quote.No));
        }

        activity.Write(ActivityKind.Survey, ActivityTexts.SurveyConverted(survey.No, quotes.Count), new ActivitySubject("surveys", survey.Id, survey.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var response = await SurveyReader.LoadAsync(db, master, survey.Id, cancellationToken) ?? throw new InvalidOperationException("The survey that was just saved is missing.");
        return new ConvertSurveyResponse(response, [.. quotes.Select(q => new ConvertedQuote(q.Id, q.No, q.Total, q.Lines.Count))]);
    }
}
