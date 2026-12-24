using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Messaging;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// Part 27 R13 to R18: queues a tracking message of an order through <see cref="ICustomerMessenger"/> (subject <c>orders</c>, so the order page and <c>orders.edit</c> handle it), in the language of the settings, with the
/// order number and the tracking link. A cancelled order and one whose link is off get nothing (null). The customer may be new in the same transaction (a converted quote), so the local view is read first.
/// By e-mail when the customer has one and SMTP is on, held for <see cref="EmailHold"/> so the office can cancel it. It only changes entities: the caller saves.
/// </summary>
internal sealed class TrackingMessenger(IApplicationDbContext db, ICustomerMessenger messenger, IPublicSiteLinks links)
{
    /// <summary>How long an automatic e-mail waits before it leaves: inspections and jobs move stages without asking anyone, so this is the office's chance to stop it.</summary>
    public static readonly TimeSpan EmailHold = TimeSpan.FromMinutes(5);

    /// <summary>The switches of the settings and the message language.</summary>
    public async Task<(TrackingSettings Settings, string Lang)> SettingsAsync(CancellationToken cancellationToken)
    {
        var s = await db.AppSettings.AsNoTracking()
            .Select(x => new { x.TrackingMsgCreated, x.TrackingMsgReady, x.TrackingMsgScheduled, x.TrackingMsgInstalled, x.TrackingShowBalance, x.TrackingMsgProduction, x.TrackingMsgQuality, x.TrackingMsgDelivered, x.CustomerMessageLang })
            .FirstAsync(cancellationToken);
        return (new TrackingSettings(s.TrackingMsgCreated, s.TrackingMsgReady, s.TrackingMsgScheduled, s.TrackingMsgInstalled, s.TrackingShowBalance, s.TrackingMsgProduction, s.TrackingMsgQuality, s.TrackingMsgDelivered), s.CustomerMessageLang);
    }

    /// <summary>
    /// Part 27 addendum: the "request received" message of a quote from the site (the reference number and the tracking link), by e-mail when the customer gave one and SMTP is on, else for the office
    /// to send (subject <c>quotes</c>). Off with the "new order" switch of the settings; once per quote (key <c>track:quote:{id}:received</c>), and once more, by e-mail only, when the customer adds an e-mail later on the tracking page (<c>:email-given</c>).
    /// A message from the contact page gets "we have your message" instead: it is not an order, so no number and no tracking link. Only adds entities: the caller saves.
    /// </summary>
    public async Task<QueueResult?> QueueQuoteReceivedAsync(Quote quote, CancellationToken cancellationToken, bool emailGivenLater = false)
    {
        var (settings, lang) = await SettingsAsync(cancellationToken);
        if (!settings.MsgCreated)
        {
            return null;
        }

        var recipient = new MessageRecipient(quote.CustomerName, quote.Phone, quote.Email);
        if (quote.Source == QuoteSource.Contact)
        {
            var name = new Dictionary<string, string>(StringComparer.Ordinal) { ["customerName"] = quote.CustomerName };
            return await messenger.QueueAsync(
                new CustomerMessageDraft(TrackingTemplates.InquiryReceived, recipient, name, lang, "quotes", quote.Id, $"inquiry:{quote.Id}:received", PreferEmail: true), cancellationToken);
        }

        if (quote.TrackingToken is not { } token)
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
                TrackingTemplates.QuoteReceived, recipient, vars, lang, "quotes", quote.Id, $"track:quote:{quote.Id}:{(emailGivenLater ? "email-given" : "received")}",
                PreferEmail: true, EmailOnly: emailGivenLater),
            cancellationToken);
    }

    public async Task<QueueResult?> QueueAsync(
        TrackedOrder order, string templateCode, string dedupeKey, string lang, IReadOnlyDictionary<string, string>? extra, CancellationToken cancellationToken, bool emailOnly = false) =>
        await DraftAsync(order, templateCode, dedupeKey, lang, extra, emailOnly, cancellationToken) is { } draft ? await messenger.QueueAsync(draft, cancellationToken) : null;

    /// <summary>What <see cref="QueueAsync"/> would send now; null for a cancelled order or a link that is off.</summary>
    public async Task<MessagePreview?> PreviewAsync(TrackedOrder order, string templateCode, string dedupeKey, string lang, CancellationToken cancellationToken) =>
        await DraftAsync(order, templateCode, dedupeKey, lang, null, false, cancellationToken) is { } draft ? await messenger.PreviewAsync(draft, cancellationToken) : null;

    /// <summary>
    /// Takes back the tracking e-mails of an order that have not left yet: those of the given templates (null: all), except the one with <paramref name="exceptKey"/>. Messages an employee sends by hand stay.
    /// </summary>
    public async Task WithdrawAsync(Guid orderId, IReadOnlyList<string>? templates, CancellationToken cancellationToken, string? exceptKey = null)
    {
        var waiting = await db.OutboundMessages
            .Where(m => m.SubjectType == "orders" && m.SubjectId == orderId && m.Status == MessageStatus.Queued && m.Channel == MessageChannel.Email
                && m.TemplateCode != null && m.TemplateCode.StartsWith(TrackingTemplates.Prefix))
            .ToListAsync(cancellationToken);
        foreach (var message in waiting.Where(m => (templates is null || templates.Contains(m.TemplateCode!)) && (exceptKey is null || m.DedupeKey != exceptKey)))
        {
            message.Withdraw();
        }
    }

    private async Task<CustomerMessageDraft?> DraftAsync(
        TrackedOrder order, string templateCode, string dedupeKey, string lang, IReadOnlyDictionary<string, string>? extra, bool emailOnly, CancellationToken cancellationToken)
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

        return new CustomerMessageDraft(
            templateCode, new MessageRecipient(customer.Name, customer.Phone, customer.Email, customer.Id), vars, lang, "orders", order.Id, dedupeKey,
            PreferEmail: true, EmailOnly: emailOnly, EmailHold: EmailHold);
    }
}
