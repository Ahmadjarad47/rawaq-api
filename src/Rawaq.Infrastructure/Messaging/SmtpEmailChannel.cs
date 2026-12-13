using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Messaging;

/// <summary>The SMTP adapter: a simple right-to-left HTML mail of the rendered text. Errors never carry the password.</summary>
public sealed class SmtpEmailChannel(IOptions<MessagingOptions> options) : IMessageChannel
{
    public MessageChannel Channel => MessageChannel.Email;

    public async Task<ChannelSendResult> SendAsync(OutboundMessage message, string? whatsappTemplateName, CancellationToken cancellationToken)
    {
        var settings = options.Value.Smtp;
        if (!settings.IsConfigured || message.ToEmail is null)
        {
            return new ChannelSendResult(false, "قناة الإيميل غير مهيأة.");
        }

        try
        {
            using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.UseSsl };
            if (settings.User.Length > 0)
            {
                client.Credentials = new NetworkCredential(settings.User, settings.Password);
            }

            var html = $"<div dir=\"{(message.Lang == "en" ? "ltr" : "rtl")}\" style=\"font-family:Tahoma,Arial,sans-serif;font-size:14px\">{WebUtility.HtmlEncode(message.Body).ReplaceLineEndings("<br>")}</div>";
            using var mail = new MailMessage { From = new MailAddress(settings.FromAddress, settings.FromName), Subject = message.EmailSubject ?? string.Empty };
            mail.To.Add(new MailAddress(message.ToEmail, message.ToName));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Body, null, MediaTypeNames.Text.Plain));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, null, MediaTypeNames.Text.Html));
            await client.SendMailAsync(mail, cancellationToken);
            return new ChannelSendResult(true, null);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException)
        {
            return new ChannelSendResult(false, $"SMTP: {ex.GetType().Name}");
        }
    }
}
