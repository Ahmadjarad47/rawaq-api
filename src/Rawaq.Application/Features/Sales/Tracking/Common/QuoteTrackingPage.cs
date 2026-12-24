using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// Part 27 addendum (quote tracking): the public tracking page of a quote request that sales has not turned into an order yet. The timeline starts with two quote steps (received, then the sales review)
/// before the six order stages; a lost quote reads as cancelled. A converted quote has no page of its own: its order took the same key, so the order page answers.
/// </summary>
internal static class QuoteTrackingPage
{
    /// <summary>The stage index of the "received" step (before the six order stages).</summary>
    public const int ReceivedStage = -2;

    /// <summary>The stage index of the "sales review" step, where an open quote stands.</summary>
    public const int ReviewStage = -1;

    public const string ReceivedKey = "received";
    public const string ReviewKey = "review";

    /// <summary>When sales gives no date, the promised day is this many days after the request (the same default as the conversion).</summary>
    public const int DefaultLeadDays = 14;

    /// <summary>The page of the open or lost quote that owns <paramref name="token"/>, or null. A contact message has none, not even with a key from before they stopped getting one.</summary>
    public static async Task<PublicTrackingResponse?> FindAsync(IApplicationDbContext db, string token, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.AsNoTracking()
            .Where(q => q.TrackingToken == token && q.Status != QuoteStatus.Converted && q.Source != QuoteSource.Contact)
            .Select(q => new { q.Id, q.No, q.CustomerName, q.Status, q.Eta, q.DoorCount, q.CreatedAt, q.UpdatedAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (quote is null)
        {
            return null;
        }

        var quoteId = quote.Id;
        var lines = await (from l in db.Set<QuoteLine>().AsNoTracking()
                           where l.QuoteId == quoteId
                           join p in db.Products.AsNoTracking() on l.ProductId equals p.Id into products
                           from p in products.DefaultIfEmpty()
                           orderby l.LineNo
                           select new PublicTrackingLine(
                               l.ProductId, p == null ? null : p.Slug, l.ProductName, l.ProductNameEn, l.DoorType, l.Family, l.Color, (int?)l.Width, (int?)l.Height, l.Qty))
            .ToListAsync(cancellationToken);

        var settings = await db.AppSettings.AsNoTracking()
            .Select(s => new { s.CompanyNameAr, s.CompanyNameEn, s.ContactPhone, s.ContactWhatsapp }).FirstAsync(cancellationToken);

        var receivedOn = KuwaitTime.DayOf(quote.CreatedAt);
        return new PublicTrackingResponse(
            quote.No,
            TrackingRules.FirstName(quote.CustomerName),
            quote.Status == QuoteStatus.Lost ? PublicTrackingState.Cancelled : PublicTrackingState.Active,
            ReviewStage,
            ReviewKey,
            receivedOn,
            quote.Eta ?? receivedOn.AddDays(DefaultLeadDays),
            Timeline(receivedOn),
            null,
            quote.DoorCount,
            lines,
            null,
            [],
            null,
            new PublicTrackingCompany(settings.CompanyNameAr, settings.CompanyNameEn),
            new PublicDoorContact(settings.ContactPhone, settings.ContactWhatsapp),
            quote.UpdatedAt ?? quote.CreatedAt,
            PublicTrackingPhase.Quote);
    }

    /// <summary>Received (done, on the request day), the sales review (where the quote stands), then the six order stages still ahead.</summary>
    public static IReadOnlyList<TrackingStep> Timeline(DateOnly receivedOn) =>
    [
        new(ReceivedStage, ReceivedKey, TrackingStepStatus.Done, receivedOn),
        new(ReviewStage, ReviewKey, TrackingStepStatus.Current, null),
        .. Enumerable.Range(0, OrderStages.Count).Select(s => new TrackingStep(s, OrderStages.Key(s), TrackingStepStatus.Upcoming, null)),
    ];
}
