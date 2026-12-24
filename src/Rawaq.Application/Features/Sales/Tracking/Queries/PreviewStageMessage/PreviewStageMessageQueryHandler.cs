using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Queries.PreviewStageMessage;

internal sealed class PreviewStageMessageQueryHandler(IApplicationDbContext db, TrackingMessenger messenger, EmailBrandLoader brand) : IQueryHandler<PreviewStageMessageQuery, StageMessagePreviewResponse>
{
    /// <summary>The logo of the public site: the preview is shown inside the admin, which is served from the same place.</summary>
    private const string PreviewLogo = "/apple-touch-icon.png";

    public async ValueTask<Result<StageMessagePreviewResponse>> Handle(PreviewStageMessageQuery query, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == query.OrderId)
            .Select(o => new { o.Stage, Tracked = new TrackedOrder(o.Id, o.No, o.Status, o.TrackingToken, o.CustomerId) }).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        if (order.Tracked.Status == OrderStatus.Cancelled)
        {
            return StageMessagePreviewResponse.Without(query.Stage, "cancelled");
        }

        if (query.Stage <= order.Stage || TrackingStageMessage.For(query.Stage) is not { } message)
        {
            return StageMessagePreviewResponse.Without(query.Stage, "none");
        }

        var (settings, lang) = await messenger.SettingsAsync(cancellationToken);
        if (await messenger.PreviewAsync(order.Tracked, message.Template, message.Key(query.OrderId), lang, cancellationToken) is not { } preview)
        {
            return StageMessagePreviewResponse.Without(query.Stage, "link-off");
        }

        if (preview.Outcome != QueueOutcome.Queued)
        {
            return StageMessagePreviewResponse.Without(query.Stage, preview.Outcome switch
            {
                QueueOutcome.Duplicate => "duplicate",
                QueueOutcome.TemplateInactive => "template-inactive",
                QueueOutcome.TooLong => "too-long",
                _ => "no-recipient",
            });
        }

        var byEmail = preview.Channel == "email";
        var html = byEmail
            ? EmailLayout.Render(message.Template, preview.Lang, preview.Subject ?? string.Empty, preview.Body!, await brand.LoadAsync(cancellationToken), PreviewLogo)
            : null;
        return new StageMessagePreviewResponse(
            query.Stage, "ready", message.Enabled(settings) && (byEmail || !message.EmailOnly), preview.Channel, preview.ToEmail, preview.Subject, preview.Body, html,
            byEmail ? (int)TrackingMessenger.EmailHold.TotalMinutes : 0);
    }
}
