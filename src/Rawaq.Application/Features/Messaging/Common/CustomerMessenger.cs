using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary><see cref="ICustomerMessenger"/>: R8 to R12. The wa.me link is built here for the manual and WhatsApp channels.</summary>
internal sealed class CustomerMessenger(IApplicationDbContext db, TemplateStore templates, IMessagingChannels channels, IClock clock, IUserContext user) : ICustomerMessenger
{
    public async Task<QueueResult> QueueAsync(CustomerMessageDraft draft, CancellationToken ct = default)
    {
        if (draft.DedupeKey is { } key)
        {
            var existing = db.OutboundMessages.Local.FirstOrDefault(m => m.DedupeKey == key)
                ?? await db.OutboundMessages.AsNoTracking().FirstOrDefaultAsync(m => m.DedupeKey == key, ct);
            if (existing is not null)
            {
                return new QueueResult(QueueOutcome.Duplicate, existing.Id, ChannelText(existing.Channel), WaLink(existing));
            }
        }

        var template = await templates.FindAsync(draft.TemplateCode, ct)
            ?? throw new InvalidOperationException($"Unknown message template '{draft.TemplateCode}'.");
        if (!template.Active)
        {
            return new QueueResult(QueueOutcome.TemplateInactive, null, null, null);
        }

        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.CustomerMessageLang, s.CompanyNameAr, s.CompanyNameEn }).FirstAsync(ct);
        var lang = draft.Lang is "ar" or "en" ? draft.Lang : settings.CustomerMessageLang;

        var values = new Dictionary<string, string>(draft.Vars, StringComparer.Ordinal);
        if (!values.ContainsKey("companyName"))
        {
            values["companyName"] = lang == "en" ? settings.CompanyNameEn : settings.CompanyNameAr;
        }

        if (!values.ContainsKey("customerName"))
        {
            values["customerName"] = draft.To.Name;
        }

        var body = TemplateText.Render(template.BodyFor(lang), values).Trim();
        if (body.Length > TemplateText.MaxLength)
        {
            return new QueueResult(QueueOutcome.TooLong, null, null, null);
        }

        var digits = PhoneNormalizer.ToDigits(draft.To.Phone);
        var email = string.IsNullOrWhiteSpace(draft.To.Email) ? null : draft.To.Email.Trim();
        var subjectTemplate = template.SubjectFor(lang);

        // R11: e-mail when asked and possible, else the WhatsApp API when on and the template is approved there, else by hand.
        MessageChannel channel;
        if (draft.PreferEmail && subjectTemplate is not null && channels.EmailEnabled && email is not null)
        {
            channel = MessageChannel.Email;
        }
        else if (digits is null)
        {
            return new QueueResult(QueueOutcome.NoRecipient, null, null, null);
        }
        else
        {
            channel = channels.WhatsAppEnabled && template.WhatsappTemplateName is not null ? MessageChannel.Whatsapp : MessageChannel.Manual;
        }

        var subject = channel == MessageChannel.Email ? TemplateText.Render(subjectTemplate!, values).Trim() : null;
        var message = OutboundMessage.Queue(
            template.Code, draft.To.CustomerId, draft.To.Name, string.IsNullOrWhiteSpace(draft.To.Phone) ? null : draft.To.Phone.Trim(), digits,
            email, lang!, channel, body, subject, draft.SubjectType, draft.SubjectId, draft.DedupeKey, clock.UtcNow, user.UserId);
        db.OutboundMessages.Add(message);
        return new QueueResult(QueueOutcome.Queued, message.Id, ChannelText(channel), WaLink(message));
    }

    /// <summary>R12: <c>https://wa.me/{digits}?text={url-encoded body}</c> for a manual or WhatsApp message.</summary>
    public static string? WaLink(OutboundMessage message) =>
        message.Channel != MessageChannel.Email && message.ToPhoneDigits is { } digits
            ? $"https://wa.me/{digits}?text={Uri.EscapeDataString(message.Body)}"
            : null;

    public static string ChannelText(MessageChannel channel) => channel.ToString().ToLowerInvariant();
}
