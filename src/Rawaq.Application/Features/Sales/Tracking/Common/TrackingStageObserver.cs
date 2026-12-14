using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// Part 27 R5, R14 and R16: every real stage change of an order is written to its history (so the public timeline can date each step), and the first arrival at "ready" (from below) and at "installed" queues
/// the matching customer message when the settings say so (keys <c>track:{id}:ready</c> and <c>track:{id}:installed</c>: a step back and forward adds nothing). Runs in the stage service's transaction; only adds rows.
/// </summary>
internal sealed class TrackingStageObserver(IApplicationDbContext db, TrackingMessenger messenger) : IOrderStageObserver
{
    public async Task OnStageChangedAsync(Order order, StageMove move, CancellationToken cancellationToken)
    {
        db.Set<OrderStageEvent>().Add(new OrderStageEvent(order.Id, move.FromStage, move.ToStage, order.StageChangedAt));

        var ready = move.ToStage == OrderStages.Ready && move.FromStage < OrderStages.Ready;
        var installed = move.ToStage == OrderStages.Installed;
        if (!ready && !installed)
        {
            return;
        }

        var (settings, lang) = await messenger.SettingsAsync(cancellationToken);
        if (ready && settings.MsgReady)
        {
            await messenger.QueueAsync(TrackedOrder.Of(order), TrackingTemplates.Ready, TrackingKeys.Ready(order.Id), lang, null, cancellationToken);
        }
        else if (installed && settings.MsgInstalled)
        {
            await messenger.QueueAsync(TrackedOrder.Of(order), TrackingTemplates.Installed, TrackingKeys.Installed(order.Id), lang, null, cancellationToken);
        }
    }
}
