using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>S18.18: the WhatsApp channel choice and the sender (three attempts, growing wait), and the Cloud API adapter against a stub server.</summary>
[Collection(ApiCollection.Name)]
public sealed class ChannelTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMessagingAsync();

    public async Task DisposeAsync()
    {
        MessagingHosts.ResetChannelFlags();
        await factory.ResetMessagingAsync();
    }

    [Fact]
    public async Task S18_18_a_template_with_a_whatsapp_name_goes_by_the_api_and_one_without_stays_manual()
    {
        var whatsapp = new FakeChannel(MessageChannel.Whatsapp);
        var clock = MessagingHosts.ClockAt(10);
        using var host = MessagingHosts.Host(factory, clock, whatsapp: whatsapp);
        var sender = host.Services.GetRequiredService<OutboundMessageSender>();

        var manual = await MessagingApi.QueueAsync(host.Services, MessagingApi.General(dedupe: "m1"));
        Assert.Equal("manual", manual.Channel);

        await factory.ExecuteAsync("UPDATE messaging.message_templates SET whatsapp_template_name = 'rawaq_general' WHERE code = 'general'");
        await MessagingApi.EvictTemplatesAsync(factory);
        var api = await MessagingApi.QueueAsync(host.Services, MessagingApi.General(phone: "99123457", dedupe: "m2"));
        Assert.Equal("whatsapp", api.Channel);
        Assert.StartsWith("https://wa.me/96599123457?text=", api.WaLink, StringComparison.Ordinal);

        Assert.Equal(1, await sender.TickAsync(CancellationToken.None));
        Assert.Single(whatsapp.Sent);
        Assert.Equal("rawaq_general", whatsapp.Sent[0].TemplateName);
        Assert.Equal("sent", await factory.ScalarAsync($"SELECT status FROM messaging.outbound_messages WHERE id = '{api.MessageId}'"));
        Assert.Equal("queued", await factory.ScalarAsync($"SELECT status FROM messaging.outbound_messages WHERE id = '{manual.MessageId}'"));
        Assert.Equal(0, await sender.TickAsync(CancellationToken.None));
    }

    [Fact]
    public async Task S18_18_a_server_that_answers_500_three_times_fails_the_message_with_its_error()
    {
        var whatsapp = new FakeChannel(MessageChannel.Whatsapp) { Fail = true };
        var clock = MessagingHosts.ClockAt(10);
        using var host = MessagingHosts.Host(factory, clock, whatsapp: whatsapp);
        var sender = host.Services.GetRequiredService<OutboundMessageSender>();
        await factory.ExecuteAsync("UPDATE messaging.message_templates SET whatsapp_template_name = 'rawaq_general' WHERE code = 'general'");
        await MessagingApi.EvictTemplatesAsync(factory);
        var queued = await MessagingApi.QueueAsync(host.Services, MessagingApi.General(dedupe: "f1"));

        Assert.Equal(1, await sender.TickAsync(CancellationToken.None));
        Assert.Equal(0, await sender.TickAsync(CancellationToken.None));
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(1, await sender.TickAsync(CancellationToken.None));
        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(1, await sender.TickAsync(CancellationToken.None));

        var row = $"FROM messaging.outbound_messages WHERE id = '{queued.MessageId}'";
        Assert.Equal("failed", await factory.ScalarAsync($"SELECT status {row}"));
        Assert.Equal("3", await factory.ScalarAsync($"SELECT attempts {row}"));
        Assert.Equal("HTTP 500", await factory.ScalarAsync($"SELECT last_error {row}"));
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, await sender.TickAsync(CancellationToken.None));
    }

    [Fact]
    public async Task The_cloud_api_adapter_posts_the_template_message_and_never_leaks_the_token()
    {
        var handler = new StubHandler(HttpStatusCode.OK);
        var options = Options.Create(new MessagingOptions { WhatsApp = new WhatsAppOptions { Enabled = true, PhoneNumberId = "777", AccessToken = "secret-token", ApiVersion = "v21.0", BaseUrl = "https://graph.test" } });
        var channel = new WhatsAppCloudChannel(new StubFactory(handler), options);
        var message = OutboundMessage.Queue("general", null, "Ali", "99123456", "96599123456", null, "ar", MessageChannel.Whatsapp, "نص الرسالة", null, null, null, null, DateTimeOffset.UtcNow, null);

        var ok = await channel.SendAsync(message, "rawaq_general", CancellationToken.None);

        Assert.True(ok.Succeeded);
        Assert.Equal("https://graph.test/v21.0/777/messages", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer secret-token", handler.Request.Headers.Authorization!.ToString());
        Assert.Contains("\"name\":\"rawaq_general\"", handler.Body, StringComparison.Ordinal);
        Assert.Contains("96599123456", handler.Body, StringComparison.Ordinal);

        var failing = new WhatsAppCloudChannel(new StubFactory(new StubHandler(HttpStatusCode.InternalServerError)), options);
        var failed = await failing.SendAsync(message, "rawaq_general", CancellationToken.None);
        Assert.False(failed.Succeeded);
        Assert.Contains("500", failed.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-token", failed.Error, StringComparison.Ordinal);
        Assert.False((await failing.SendAsync(message, null, CancellationToken.None)).Succeeded);
    }

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent("{\"error\":\"server\"}") };
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
