using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// Part 27 R5, R14 and R16: every real stage change of an order is written to its history (so the public timeline can date each step), and reaching a stage from below queues its customer message when the settings, or
/// the employee who moved the order, say so (one key per stage: a step back and forward adds nothing). A step back withdraws the e-mails of the later stages that have not left yet.
/// Runs in the stage service's transaction and never saves.
/// </summary>
internal sealed class TrackingStageObserver(IApplicationDbContext db, TrackingMessenger messenger) : IOrderStageObserver
{
    public async Task OnStageChangedAsync(Order order, StageMove move, CancellationToken cancellationToken)
    {
        db.Set<OrderStageEvent>().Add(new OrderStageEvent(order.Id, move.FromStage, move.ToStage, order.StageChangedAt));

        if (move.ToStage < move.FromStage)
        {
            await messenger.WithdrawAsync(order.Id, TrackingStageMessage.TemplatesAbove(move.ToStage), cancellationToken);
            return;
        }

        if (move.NotifyCustomer == false || TrackingStageMessage.For(move.ToStage) is not { } message)
        {
            return;
        }

        var (settings, lang) = await messenger.SettingsAsync(cancellationToken);
        var asked = move.NotifyCustomer == true;
        if (asked || message.Enabled(settings))
        {
            await messenger.QueueAsync(TrackedOrder.Of(order), message.Template, message.Key(order.Id), lang, null, cancellationToken, message.EmailOnly && !asked);
        }
    }
}
