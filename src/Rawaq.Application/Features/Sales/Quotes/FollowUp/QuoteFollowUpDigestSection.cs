using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.FollowUp;

/// <summary>
/// Spec 22 R12: the digest section <c>quotes</c>, which replaces the «new quotes» section of part 18: the quotes that need a follow-up, the ones about to expire and the expired ones
/// that nobody closed. Empty when all three are zero.
/// </summary>
internal sealed class QuoteFollowUpDigestSection(IApplicationDbContext db) : IDigestSection
{
    public string Code => "quotes";

    public int Order => 50;

    public async Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct)
    {
        var last = day.AddDays((await QuoteSettingsReader.LoadAsync(db, ct)).ExpiringDays);
        var counts = await db.Quotes.AsNoTracking()
            .Where(q => q.Status == QuoteStatus.New || q.Status == QuoteStatus.Contacted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Due = g.Count(q => q.FollowUpAt != null && q.FollowUpAt <= day),
                Expiring = g.Count(q => q.Source != QuoteSource.Contact && q.ValidUntil >= day && q.ValidUntil <= last),
                Expired = g.Count(q => q.Source != QuoteSource.Contact && q.ValidUntil < day),
            })
            .FirstOrDefaultAsync(ct);
        if (counts is null || (counts.Due == 0 && counts.Expiring == 0 && counts.Expired == 0))
        {
            return null;
        }

        var lines = new List<LocalizedText>();
        if (counts.Due > 0)
        {
            lines.Add(new LocalizedText($"عروض بدها متابعة: {counts.Due}", $"Quotes to follow up: {counts.Due}"));
        }

        if (counts.Expiring > 0)
        {
            lines.Add(new LocalizedText($"بتنتهي قريباً: {counts.Expiring}", $"Expiring soon: {counts.Expiring}"));
        }

        if (counts.Expired > 0)
        {
            lines.Add(new LocalizedText($"منتهية وما انسكّرت: {counts.Expired}", $"Expired and still open: {counts.Expired}"));
        }

        var link = counts.Due > 0 ? "/admin/quotes?followUp=due" : counts.Expiring > 0 ? "/admin/quotes?followUp=expiring" : "/admin/quotes?followUp=expired";
        var severity = counts.Due > 0 || counts.Expired > 0 ? NotificationSeverity.Warn : NotificationSeverity.Info;
        return new DigestBlock(Code, Order, new LocalizedText("عروض الأسعار", "Quotes"), lines, link, severity);
    }
}
