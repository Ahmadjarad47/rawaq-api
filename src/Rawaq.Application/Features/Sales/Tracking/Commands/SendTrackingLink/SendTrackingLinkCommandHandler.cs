using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.SendTrackingLink;

internal sealed class SendTrackingLinkCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, TrackingMessenger messenger, IClock clock)
    : ICommandHandler<SendTrackingLinkCommand, TrackingSendResponse>
{
    public async ValueTask<Result<TrackingSendResponse>> Handle(SendTrackingLinkCommand command, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == command.OrderId)
            .Select(o => new TrackedOrder(o.Id, o.No, o.Status, o.TrackingToken, o.CustomerId)).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return TrackingErrors.OrderCancelled;
        }

        if (order.Token is not { } token)
        {
            return TrackingErrors.Disabled;
        }

        var (_, lang) = await messenger.SettingsAsync(cancellationToken);
        var result = await messenger.QueueAsync(order, TrackingTemplates.Link, TrackingKeys.Manual(order.Id, clock.Today, token), lang, null, cancellationToken);
        switch (result?.Outcome)
        {
            case QueueOutcome.Queued or QueueOutcome.Duplicate:
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return new TrackingSendResponse(result.MessageId!.Value, result.Channel!, result.WaLink, result.Outcome == QueueOutcome.Duplicate);
            case QueueOutcome.TooLong:
                return TrackingErrors.MessageTooLong;
            case QueueOutcome.NoRecipient:
                return TrackingErrors.NoRecipient;
            default:
                return TrackingErrors.TemplateInactive;
        }
    }
}
