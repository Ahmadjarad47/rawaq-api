using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>The real SMTP adapter against a small SMTP server on this machine, and the branded layout it sends.</summary>
[Collection(ApiCollection.Name)]
public sealed class SmtpEmailTests(ApiFactory factory)
{
    private static readonly EmailBrand Brand = new("رواق", "Rawaq", "+965 9912 3456", "96599123456", "info@rawaq.test", "https://rawaq.test");

    [Fact]
    public async Task The_mail_carries_the_text_the_branded_html_and_the_logo()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var received = ReceiveAsync(listener);
        await using var scope = factory.Services.CreateAsyncScope();
        var options = Options.Create(new MessagingOptions
        {
            Smtp = new SmtpOptions { Enabled = true, Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port, UseSsl = false, FromAddress = "info@rawaq.test", FromName = "رواق" },
        });
        var message = OutboundMessage.Queue(
            "tracking-production", null, "أحمد", null, null, "customer@rawaq.test", "ar", MessageChannel.Email, "بدأنا تصنيع طلبك ORD-2026-00001.", "بدأنا التصنيع", null, null, null, DateTimeOffset.UtcNow, null);

        var result = await new SmtpEmailChannel(options, scope.ServiceProvider.GetRequiredService<EmailBrandLoader>()).SendAsync(message, null, CancellationToken.None);
        Assert.True(result.Succeeded, result.Error);
        var mail = await received.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("RCPT TO:<customer@rawaq.test>", mail, StringComparison.Ordinal);
        Assert.Contains($"Message-ID: <{message.Id:N}@rawaq.test>", mail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("text/plain", mail, StringComparison.Ordinal);
        Assert.Contains("text/html", mail, StringComparison.Ordinal);
        Assert.Contains("image/png", mail, StringComparison.Ordinal);
        Assert.Contains($"<{EmailLayout.LogoCid}>", mail, StringComparison.Ordinal);
    }

    [Fact]
    public void Our_own_link_becomes_the_button_and_its_introduction_leaves_the_text()
    {
        var html = WebUtility.HtmlDecode(EmailLayout.Render("tracking-ready", "ar", "s", "طلبك ORD-2026-00001 جاهز. التفاصيل: https://rawaq.test/track/abc", Brand, "cid:x"));
        Assert.Contains("href=\"https://rawaq.test/track/abc\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("التفاصيل:", html, StringComparison.Ordinal);
        Assert.Contains("المرحلة 4 من 6: جاهز للتسليم", html, StringComparison.Ordinal);
        Assert.Contains("dir=\"rtl\"", html, StringComparison.Ordinal);
        Assert.Contains("Stage 4 of 6", EmailLayout.Render("tracking-ready", "en", "s", "ready", Brand, "cid:x"), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_is_escaped_and_a_foreign_link_never_becomes_a_button()
    {
        var html = EmailLayout.Render("general", "ar", "<b>s</b>", "<script>alert(1)</script> https://evil.test/x https://rawaq.test.evil.test/y", Brand, "cid:x");
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>s</b>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"https://evil.test", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"https://rawaq.test.evil", html, StringComparison.Ordinal);
    }

    /// <summary>Accepts one mail and returns the whole conversation.</summary>
    private static async Task<string> ReceiveAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
        await using var writer = new StreamWriter(client.GetStream(), Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        var log = new StringBuilder();
        var data = false;
        await writer.WriteLineAsync("220 test");
        while (await reader.ReadLineAsync() is { } line)
        {
            log.AppendLine(line);
            if (data)
            {
                if (line == ".")
                {
                    data = false;
                    await writer.WriteLineAsync("250 ok");
                    return log.ToString();
                }

                continue;
            }

            data = line == "DATA";
            await writer.WriteLineAsync(data ? "354 go" : "250 ok");
        }

        return log.ToString();
    }
}
