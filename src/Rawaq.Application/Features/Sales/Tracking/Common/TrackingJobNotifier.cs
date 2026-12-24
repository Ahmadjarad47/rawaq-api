using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// Part 27 R15: a planned or on-the-way delivery or installation job queues the "visit booked" message with its day, half-day and team, when the settings say so. The key holds the order, the kind, the day and the
/// half-day, so a moved visit is a new message and a new team or address alone is not. Runs in the job handler's transaction; only adds rows.
/// </summary>
internal sealed class TrackingJobNotifier(IApplicationDbContext db, TrackingMessenger messenger) : IJobScheduleObserver
{
    public async Task OnJobScheduledAsync(Job job, CancellationToken cancellationToken)
    {
        if (job.Status is not (JobStatus.Planned or JobStatus.OnTheWay))
        {
            return;
        }

        var (settings, lang) = await messenger.SettingsAsync(cancellationToken);
        if (!settings.MsgScheduled)
        {
            return;
        }

        var orderId = job.OrderId;
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == orderId)
            .Select(o => new TrackedOrder(o.Id, o.No, o.Status, o.TrackingToken, o.CustomerId)).FirstOrDefaultAsync(cancellationToken);
        var teamId = job.TeamId;
        var team = await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => new { t.Name, t.NameEn }).FirstOrDefaultAsync(cancellationToken);
        if (order is null || team is null)
        {
            return;
        }

        var extra = new Dictionary<string, string>
        {
            ["date"] = TrackingVisitText.Date(job.JobDate, lang),
            ["window"] = TrackingVisitText.Window(job.Window, lang),
            ["teamName"] = lang == "en" && !string.IsNullOrWhiteSpace(team.NameEn) ? team.NameEn : team.Name,
        };
        var template = job.Kind == TeamKind.Delivery ? TrackingTemplates.Delivery : TrackingTemplates.Installation;
        var key = TrackingKeys.Visit(orderId, job.Kind, job.JobDate, job.Window);
        // A visit moved while its e-mail is still held: the customer gets the new time only.
        await messenger.WithdrawAsync(orderId, [template], cancellationToken, exceptKey: key);
        await messenger.QueueAsync(order, template, key, lang, extra, cancellationToken);
    }
}
