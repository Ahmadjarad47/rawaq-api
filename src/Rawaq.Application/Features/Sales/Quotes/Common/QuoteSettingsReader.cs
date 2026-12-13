using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>Reads the quote follow-up settings (spec 22 R16) from the settings document: the four columns only.</summary>
internal static class QuoteSettingsReader
{
    public static async Task<QuoteSettings> LoadAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.AsNoTracking()
            .Select(s => new { s.QuoteValidDays, s.QuoteFollowupDays, s.QuoteExpiringDays, s.QuoteReminderMax })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? QuoteSettings.Defaults : new QuoteSettings(row.QuoteValidDays, row.QuoteFollowupDays, row.QuoteExpiringDays, row.QuoteReminderMax);
    }
}
