using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Messaging;

/// <summary>The SMTP adapter: the rendered text as plain text and as the branded HTML of <see cref="EmailLayout"/>, with the logo attached to the mail (nothing is loaded from the web). Errors never carry the password.</summary>
public sealed class SmtpEmailChannel(IOptions<MessagingOptions> options, EmailBrandLoader brand) : IMessageChannel
{
    private const string LogoResource = "Rawaq.Infrastructure.Messaging.Resources.email-logo.png";

    /// <summary>A mail server that never answers must not hold the sender (and its database transaction).</summary>
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

    public MessageChannel Channel => MessageChannel.Email;

    public async Task<ChannelSendResult> SendAsync(OutboundMessage message, string? whatsappTemplateName, CancellationToken cancellationToken)
    {
        var settings = options.Value.Smtp;
        if (!settings.IsConfigured || message.ToEmail is null)
        {
            return new ChannelSendResult(false, "قناة الإيميل غير مهيأة.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        try
        {
            using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.UseSsl };
            if (settings.User.Length > 0)
            {
                client.Credentials = new NetworkCredential(settings.User, settings.Password);
            }

            var subject = message.EmailSubject ?? string.Empty;
            var html = EmailLayout.Render(message.TemplateCode, message.Lang, subject, message.Body, await brand.LoadAsync(cancellationToken), $"cid:{EmailLayout.LogoCid}");
            await using var logo = typeof(SmtpEmailChannel).Assembly.GetManifestResourceStream(LogoResource) ?? throw new InvalidOperationException("The e-mail logo is missing from the build.");
            var htmlView = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html);
            htmlView.LinkedResources.Add(new LinkedResource(logo, MediaTypeNames.Image.Png) { ContentId = EmailLayout.LogoCid, TransferEncoding = TransferEncoding.Base64 });
            using var mail = new MailMessage { From = new MailAddress(settings.FromAddress, settings.FromName), Subject = subject, SubjectEncoding = Encoding.UTF8, HeadersEncoding = Encoding.UTF8 };
            // System.Net.Mail writes no Message-ID, and Gmail rejects or junks mail without one; the row id keeps it the same on a retry.
            mail.Headers.Add("Message-ID", $"<{message.Id:N}@{mail.From.Host}>");
            mail.To.Add(new MailAddress(message.ToEmail, message.ToName));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Body, Encoding.UTF8, MediaTypeNames.Text.Plain));
            mail.AlternateViews.Add(htmlView);
            await client.SendMailAsync(mail, timeout.Token);
            return new ChannelSendResult(true, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ChannelSendResult(false, "SMTP: Timeout");
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException)
        {
            return new ChannelSendResult(false, $"SMTP: {ex.GetType().Name}");
        }
    }
}
