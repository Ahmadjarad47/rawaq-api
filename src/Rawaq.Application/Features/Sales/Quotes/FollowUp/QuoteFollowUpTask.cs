using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.FollowUp;

/// <summary>
/// Spec 22 R11: the daily task <c>quote-followup</c>. At most two notifications a day for the holders of <c>quotes.edit</c>: the open quotes whose follow-up day has come (the count and the five
/// oldest by name, severity warn) and the open quotes about to end (info). Nothing when a count is zero. Idempotent: the dedupe keys carry the day.
/// </summary>
internal sealed class QuoteFollowUpTask(IApplicationDbContext db, INotifier notifier) : IDailyTask
{
    public const string TaskCode = "quote-followup";
    public const string Kind = "quote-followup";
    private const int Listed = 5;

    public string Code => TaskCode;

    public LocalizedText Name => new("متابعة عروض الأسعار", "Quote follow-up");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var expiringDays = (await QuoteSettingsReader.LoadAsync(db, ct)).ExpiringDays;
        var open = db.Quotes.AsNoTracking().Where(q => q.Status == QuoteStatus.New || q.Status == QuoteStatus.Contacted);
        var stamp = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var dueQuery = open.Where(q => q.FollowUpAt != null && q.FollowUpAt <= day);
        var due = await dueQuery.CountAsync(ct);
        if (due > 0)
        {
            var oldest = await dueQuery.OrderBy(q => q.FollowUpAt).ThenBy(q => q.No).Take(Listed).Select(q => new { q.No, q.CustomerName }).ToListAsync(ct);
            var names = string.Join("، ", oldest.Select(q => $"{q.No} ({q.CustomerName})"));
            var namesEn = string.Join(", ", oldest.Select(q => $"{q.No} ({q.CustomerName})"));
            await notifier.NotifyAsync(
                new NotificationDraft(
                    Kind, NotificationSeverity.Warn,
                    new LocalizedText("عروض بدها متابعة", "Quotes to follow up"),
                    new LocalizedText($"في {due} عروض بدها متابعة اليوم: {names}", $"{due} quotes need a follow-up today: {namesEn}"),
                    "/admin/quotes?followUp=due", Permissions.QuotesEdit, null, DedupeKey: $"quote-followup:{stamp}"),
                ct);
        }

        var last = day.AddDays(expiringDays);
        var expiring = await open.CountAsync(q => q.Source != QuoteSource.Contact && q.ValidUntil >= day && q.ValidUntil <= last, ct);
        if (expiring > 0)
        {
            await notifier.NotifyAsync(
                new NotificationDraft(
                    Kind, NotificationSeverity.Info,
                    new LocalizedText("عروض بتنتهي قريباً", "Quotes about to expire"),
                    new LocalizedText($"{expiring} عروض بتنتهي خلال {expiringDays} أيام", $"{expiring} quotes expire within {expiringDays} days"),
                    "/admin/quotes?followUp=expiring", Permissions.QuotesEdit, null, DedupeKey: $"quote-expiring:{stamp}"),
                ct);
        }

        return new DailyTaskResult($"بدها متابعة: {due}، بتنتهي قريباً: {expiring}");
    }
}
