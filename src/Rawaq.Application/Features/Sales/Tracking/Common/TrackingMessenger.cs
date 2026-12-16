using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// Part 27 R13 to R18: queues a tracking message of an order through <see cref="ICustomerMessenger"/> (subject <c>orders</c>, so the order page and <c>orders.edit</c> handle it), in the language of the settings, with the
/// order number and the tracking link. A cancelled order and one whose link is off get nothing (null). The customer may be new in the same transaction (a converted quote), so the local view is read first.
/// It only adds entities: the caller saves.
/// </summary>
internal sealed class TrackingMessenger(IApplicationDbContext db, ICustomerMessenger messenger, IPublicSiteLinks links)
{
    /// <summary>The switches of the settings and the message language.</summary>
    public async Task<(TrackingSettings Settings, string Lang)> SettingsAsync(CancellationToken cancellationToken)
    {
        var s = await db.AppSettings.AsNoTracking()
            .Select(x => new { x.TrackingMsgCreated, x.TrackingMsgReady, x.TrackingMsgScheduled, x.TrackingMsgInstalled, x.TrackingShowBalance, x.CustomerMessageLang })
            .FirstAsync(cancellationToken);
        return (new TrackingSettings(s.TrackingMsgCreated, s.TrackingMsgReady, s.TrackingMsgScheduled, s.TrackingMsgInstalled, s.TrackingShowBalance), s.CustomerMessageLang);
    }

    /// <summary>
    /// Part 27 addendum: the "request received" message of a quote from the site (the reference number and the tracking link), by e-mail when the customer gave one and SMTP is on, else for the office
    /// to send (subject <c>quotes</c>). Off with the "new order" switch of the settings; once per quote (key <c>track:quote:{id}:received</c>). Only adds entities: the caller saves.
    /// </summary>
    public async Task<QueueResult?> QueueQuoteReceivedAsync(Quote quote, CancellationToken cancellationToken)
    {
        if (quote.TrackingToken is not { } token)
        {
            return null;
        }

        var (settings, lang) = await SettingsAsync(cancellationToken);
        if (!settings.MsgCreated)
        {
            return null;
        }

        var vars = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["customerName"] = quote.CustomerName,
            ["quoteNo"] = quote.No,
            ["link"] = links.Track(token),
        };
        return await messenger.QueueAsync(
            new CustomerMessageDraft(
                TrackingTemplates.QuoteReceived, new MessageRecipient(quote.CustomerName, quote.Phone, quote.Email), vars, lang, "quotes", quote.Id, $"track:quote:{quote.Id}:received",
                PreferEmail: true),
            cancellationToken);
    }

    public async Task<QueueResult?> QueueAsync(
        TrackedOrder order, string templateCode, string dedupeKey, string lang, IReadOnlyDictionary<string, string>? extra, CancellationToken cancellationToken)
    {
        if (order.Status == OrderStatus.Cancelled || order.Token is not { } token)
        {
            return null;
        }

        var customerId = order.CustomerId;
        var local = db.Customers.Local.FirstOrDefault(c => c.Id == customerId);
        var customer = local is not null
            ? new { local.Id, local.Name, local.Phone, local.Email }
            : await db.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => new { c.Id, c.Name, c.Phone, c.Email }).FirstAsync(cancellationToken);

        var vars = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["customerName"] = customer.Name,
            ["orderNo"] = order.No,
            ["link"] = links.Track(token),
        };
        foreach (var (key, value) in extra ?? new Dictionary<string, string>())
        {
            vars[key] = value;
        }

        return await messenger.QueueAsync(
            new CustomerMessageDraft(templateCode, new MessageRecipient(customer.Name, customer.Phone, customer.Email, customer.Id), vars, lang, "orders", order.Id, dedupeKey),
            cancellationToken);
    }
}
