using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Messaging;

/// <summary>
/// The WhatsApp Cloud API adapter. A company-initiated message must be an approved template, so the message goes out as the template named in <c>whatsapp_template_name</c> with the
/// rendered text as its single body parameter. Errors keep the HTTP status and a short answer, never the token.
/// </summary>
public sealed class WhatsAppCloudChannel(IHttpClientFactory httpClients, IOptions<MessagingOptions> options) : IMessageChannel
{
    public const string ClientName = "whatsapp";

    public MessageChannel Channel => MessageChannel.Whatsapp;

    public async Task<ChannelSendResult> SendAsync(OutboundMessage message, string? whatsappTemplateName, CancellationToken cancellationToken)
    {
        var settings = options.Value.WhatsApp;
        if (!settings.IsConfigured || whatsappTemplateName is null || message.ToPhoneDigits is null)
        {
            return new ChannelSendResult(false, "قناة واتساب غير مهيأة أو القالب بلا اسم معتمد.");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{settings.BaseUrl.TrimEnd('/')}/{settings.ApiVersion}/{settings.PhoneNumberId}/messages")
            {
                Content = JsonContent.Create(new
                {
                    messaging_product = "whatsapp",
                    to = message.ToPhoneDigits,
                    type = "template",
                    template = new
                    {
                        name = whatsappTemplateName,
                        language = new { code = message.Lang },
                        components = new[] { new { type = "body", parameters = new[] { new { type = "text", text = message.Body } } } },
                    },
                }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.AccessToken);
            using var response = await httpClients.CreateClient(ClientName).SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return new ChannelSendResult(true, null);
            }

            var answer = await response.Content.ReadAsStringAsync(cancellationToken);
            return new ChannelSendResult(false, $"WhatsApp {(int)response.StatusCode}: {(answer.Length > 200 ? answer[..200] : answer)}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new ChannelSendResult(false, $"WhatsApp: {ex.GetType().Name}");
        }
    }
}
