using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>
/// R2 and R3 (spec 25): the daily task <c>reviews-requests</c>. Every pending review whose order is not cancelled and whose install day plus the delay has come gets its request message queued (key
/// <c>review:{orderId}:1</c>) and becomes requested. A customer with no usable phone, or a template that is off, stays pending and is counted in the run line. Nothing happens when the requests are switched off.
/// At most <see cref="MaxPerRun"/> reviews per run, oldest first, so the first run after the part is switched on does not flood the customers. It only adds entities: the runner saves and commits.
/// </summary>
internal sealed class ReviewRequestTask(IApplicationDbContext db, ReviewRequestor requestor) : IDailyTask
{
    public const string TaskCode = "reviews-requests";
    public const int MaxPerRun = 200;

    public string Code => TaskCode;

    public LocalizedText Name => new("طلبات التقييم بعد التركيب", "Post-installation review requests");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.ReviewRequestsEnabled, s.ReviewRequestDelayDays, s.ReviewLinkValidDays }).FirstAsync(ct);
        if (!settings.ReviewRequestsEnabled)
        {
            return new DailyTaskResult("طلبات التقييم متوقفة");
        }

        var latest = day.AddDays(-settings.ReviewRequestDelayDays);
        var ids = await (from r in db.Reviews.AsNoTracking()
                         where r.Status == ReviewStatus.Pending && r.InstalledOn <= latest
                         join o in db.Orders.AsNoTracking() on r.OrderId equals o.Id
                         where o.Status != OrderStatus.Cancelled
                         orderby r.InstalledOn, r.Id
                         select r.Id).Take(MaxPerRun).ToListAsync(ct);

        int queued = 0, skipped = 0;
        foreach (var id in ids)
        {
            var review = await db.Reviews.FirstAsync(r => r.Id == id, ct);
            var outcome = await requestor.SendAsync(review, settings.ReviewLinkValidDays, ct);
            if (outcome == QueueOutcome.Queued)
            {
                queued++;
            }
            else if (outcome != QueueOutcome.Duplicate)
            {
                skipped++;
            }
        }

        return new DailyTaskResult($"أُضيف {queued} طلب تقييم، وتخطّي {skipped} (بلا هاتف صالح أو القالب موقوف)");
    }
}
