using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.PublicSite;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Reads the tracking state of one order for the office: the link and the tracking messages of the order.</summary>
internal static class OrderTrackingReader
{
    public static async Task<OrderTrackingResponse?> LoadAsync(IApplicationDbContext db, IPublicSiteLinks links, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new { o.TrackingToken, o.Version }).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return null;
        }

        var messages = await db.OutboundMessages.AsNoTracking()
            .Where(m => m.SubjectType == "orders" && m.SubjectId == orderId && m.TemplateCode != null && m.TemplateCode.StartsWith(TrackingTemplates.Prefix))
            .OrderByDescending(m => m.QueuedAt).ThenByDescending(m => m.Id)
            .Take(50)
            .Select(m => new TrackingMessageItem(m.Id, m.TemplateCode!, m.Status, m.Channel, m.QueuedAt, m.SentAt, m.NextAttemptAt, m.Version))
            .ToListAsync(cancellationToken);
        return new OrderTrackingResponse(order.TrackingToken is not null, order.TrackingToken is { } token ? links.Track(token) : null, messages, order.Version);
    }
}
