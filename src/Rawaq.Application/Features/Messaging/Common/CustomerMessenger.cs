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
        var (outcome, message) = await PrepareAsync(draft, ct);
        if (message is null)
        {
            return new QueueResult(outcome, null, null, null);
        }

        if (outcome == QueueOutcome.Queued)
        {
            db.OutboundMessages.Add(message);
        }

        return new QueueResult(outcome, message.Id, ChannelText(message.Channel), WaLink(message));
    }

    public async Task<MessagePreview> PreviewAsync(CustomerMessageDraft draft, CancellationToken ct = default)
    {
        var (outcome, message) = await PrepareAsync(draft, ct);
        return message is null
            ? new MessagePreview(outcome, null, draft.Lang ?? "ar", null, null, null)
            : new MessagePreview(outcome, ChannelText(message.Channel), message.Lang, message.ToEmail, message.EmailSubject, message.Body);
    }

    /// <summary>Renders the draft into a message that is not added yet, or finds the one its key already has.</summary>
    private async Task<(QueueOutcome Outcome, OutboundMessage? Message)> PrepareAsync(CustomerMessageDraft draft, CancellationToken ct)
    {
        if (draft.DedupeKey is { } key)
        {
            var existing = db.OutboundMessages.Local.FirstOrDefault(m => m.DedupeKey == key)
                ?? await db.OutboundMessages.AsNoTracking().FirstOrDefaultAsync(m => m.DedupeKey == key, ct);
            if (existing is not null)
            {
                return (QueueOutcome.Duplicate, existing);
            }
        }

        var template = await templates.FindAsync(draft.TemplateCode, ct)
            ?? throw new InvalidOperationException($"Unknown message template '{draft.TemplateCode}'.");
        if (!template.Active)
        {
            return (QueueOutcome.TemplateInactive, null);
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
            return (QueueOutcome.TooLong, null);
        }

        var digits = PhoneNormalizer.ToDigits(draft.To.Phone);
        var email = string.IsNullOrWhiteSpace(draft.To.Email) ? null : draft.To.Email.Trim();
        var subjectTemplate = string.IsNullOrWhiteSpace(draft.EmailSubject) ? template.SubjectFor(lang) : draft.EmailSubject;

        // R11: e-mail when asked and possible, else the WhatsApp API when on and the template is approved there, else by hand.
        MessageChannel channel;
        if (draft.PreferEmail && subjectTemplate is not null && channels.EmailEnabled && email is not null)
        {
            channel = MessageChannel.Email;
        }
        else if (draft.EmailOnly || digits is null)
        {
            return (QueueOutcome.NoRecipient, null);
        }
        else
        {
            channel = channels.WhatsAppEnabled && template.WhatsappTemplateName is not null ? MessageChannel.Whatsapp : MessageChannel.Manual;
        }

        // A long customer or company name must not overflow the column, and a line break would break the mail header.
        var subject = channel == MessageChannel.Email ? OneLine(TemplateText.Render(subjectTemplate!, values)) : null;
        var now = clock.UtcNow;
        var message = OutboundMessage.Queue(
            template.Code, draft.To.CustomerId, draft.To.Name, string.IsNullOrWhiteSpace(draft.To.Phone) ? null : draft.To.Phone.Trim(), digits,
            email, lang!, channel, body, subject, draft.SubjectType, draft.SubjectId, draft.DedupeKey, now, user.UserId,
            channel == MessageChannel.Email && draft.EmailHold is { } hold ? now + hold : null);
        return (QueueOutcome.Queued, message);
    }

    /// <summary>R12: <c>https://wa.me/{digits}?text={url-encoded body}</c> for a manual or WhatsApp message.</summary>
    public static string? WaLink(OutboundMessage message) =>
        message.Channel != MessageChannel.Email && message.ToPhoneDigits is { } digits
            ? $"https://wa.me/{digits}?text={Uri.EscapeDataString(message.Body)}"
            : null;

    private static string OneLine(string text)
    {
        var line = string.Join(' ', text.Split(['\r', '\n', '\t', ' '], StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= MessageTemplate.SubjectMaxLength ? line : line[..(MessageTemplate.SubjectMaxLength - 1)] + "…";
    }

    public static string ChannelText(MessageChannel channel) => channel.ToString().ToLowerInvariant();
}
