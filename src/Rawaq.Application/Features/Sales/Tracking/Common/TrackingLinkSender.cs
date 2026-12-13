using Rawaq.Application.Abstractions.Sales;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27 R13: a new order (created or converted from a quote) queues the tracking link message when the settings say so (key <c>track:{id}:created</c>). A customer with no usable phone is skipped quietly.</summary>
internal sealed class TrackingLinkSender(TrackingMessenger messenger) : IOrderCreatedObserver
{
    public async Task OnOrderCreatedAsync(Order order, CancellationToken cancellationToken)
    {
        var (settings, lang) = await messenger.SettingsAsync(cancellationToken);
        if (settings.MsgCreated)
        {
            await messenger.QueueAsync(TrackedOrder.Of(order), TrackingTemplates.Link, TrackingKeys.Created(order.Id), lang, null, cancellationToken);
        }
    }
}
