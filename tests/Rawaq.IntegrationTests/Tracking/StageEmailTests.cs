using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Messaging;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>Part 27, stage e-mails: one e-mail per stage, held five minutes, with the office's choice at the stage change, the cancel, and what takes a waiting e-mail back.</summary>
[Collection(ApiCollection.Name)]
public sealed class StageEmailTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Address = "customer@rawaq.test";

    private readonly FakeChannel _email = new(MessageChannel.Email);
    private readonly FakeTimeProvider _clock = MessagingHosts.ClockAt(10);

    public Task InitializeAsync() => TrackingApi.ResetAsync(factory);

    public async Task DisposeAsync()
    {
        MessagingHosts.ResetChannelFlags();
        await factory.ExecuteAsync($"UPDATE crm.customers SET email = NULL WHERE email = '{Address}'");
        await TrackingApi.ResetAsync(factory);
    }

    private async Task<(WebApplicationFactory<Program> Host, HttpClient Owner, Guid Order)> StartAsync(bool withEmail = true)
    {
        var host = MessagingHosts.Host(factory, _clock, email: _email);
        using var signIn = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Authorization = signIn.DefaultRequestHeaders.Authorization;
        var id = OrdersApi.IdOf(await OrdersApi.CreateSimpleAsync(owner, await OrdersApi.ProductsAsync(owner)));
        await factory.ExecuteAsync($"UPDATE crm.customers SET email = {(withEmail ? $"'{Address}'" : "NULL")} WHERE id = (SELECT customer_id FROM sales.orders WHERE id = '{id}')");
        await factory.ExecuteAsync("DELETE FROM messaging.outbound_messages");
        return (host, owner, id);
    }

    private static async Task MoveAsync(HttpClient client, Guid id, int stage, bool? notify = null)
    {
        var response = await IdentityApi.SendAsync(client, HttpMethod.Patch, $"/api/v1/orders/{id}/stage", OrdersApi.Etag(await OrdersApi.GetAsync(client, id)), new { stage, notifyCustomer = notify });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private Task<string> StatusAsync(Guid id, string template) =>
        factory.ScalarAsync($"SELECT coalesce(string_agg(status || ':' || channel, ',' ORDER BY queued_at), '') FROM messaging.outbound_messages WHERE subject_id = '{id}' AND template_code = '{template}'");

    [Fact]
    public async Task Every_stage_sends_one_email_after_the_hold_and_never_before()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        var sender = host.Services.GetRequiredService<OutboundMessageSender>();
        for (var stage = 1; stage <= 5; stage++)
        {
            await MoveAsync(owner, id, stage);
        }

        Assert.Equal(0, await sender.TickAsync(CancellationToken.None));
        _clock.Advance(TimeSpan.FromMinutes(5));
        await sender.TickAsync(CancellationToken.None);

        var subjects = _email.Sent.Where(m => m.To == Address).Select(m => m.Subject!).ToList();
        Assert.Equal(5, subjects.Count);
        Assert.Contains(subjects, s => s.StartsWith("بدأنا تصنيع طلبك ORD-", StringComparison.Ordinal));
        Assert.Contains(subjects, s => s.Contains("فحص الجودة", StringComparison.Ordinal));
        Assert.Contains(subjects, s => s.Contains("جاهز للتسليم", StringComparison.Ordinal));
        Assert.Contains(subjects, s => s.StartsWith("تم تسليم طلبك", StringComparison.Ordinal));
        Assert.Contains(subjects, s => s.StartsWith("تم تركيب أبواب طلبك", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_office_can_skip_the_message_or_send_one_the_settings_switched_off()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        await MoveAsync(owner, id, 1, notify: false);
        Assert.Equal(string.Empty, await StatusAsync(id, "tracking-production"));

        await factory.ExecuteAsync("UPDATE masterdata.settings SET tracking_msg_quality = false, tracking_msg_ready = false");
        await MoveAsync(owner, id, 2, notify: true);
        Assert.Equal("queued:email", await StatusAsync(id, "tracking-quality"));
        await MoveAsync(owner, id, 3);
        Assert.Equal(string.Empty, await StatusAsync(id, "tracking-ready"));
    }

    [Fact]
    public async Task A_waiting_email_is_cancelled_by_an_orders_editor_and_never_leaves_and_cannot_be_marked_sent()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        await MoveAsync(owner, id, 1);
        var row = (await TrackingApi.StateOkAsync(owner, id)).GetProperty("messages")[0];
        Assert.Equal(_clock.GetUtcNow().AddMinutes(5), row.GetProperty("nextAttemptAt").GetDateTimeOffset());
        var message = row.GetProperty("id").GetGuid();
        var etag = $"\"{row.GetProperty("version").GetUInt32()}\"";
        using var editor = AftersalesApi.ClientWith(factory, "orders.view", "orders.edit");

        Assert.Equal(HttpStatusCode.Conflict, (await MessagingApi.ActAsync(owner, message, "sent", etag)).StatusCode);
        var cancelled = await MessagingApi.ActAsync(editor, message, "cancel", etag);
        Assert.True(cancelled.IsSuccessStatusCode, await cancelled.Content.ReadAsStringAsync());

        _clock.Advance(TimeSpan.FromMinutes(10));
        await host.Services.GetRequiredService<OutboundMessageSender>().TickAsync(CancellationToken.None);
        Assert.DoesNotContain(_email.Sent, m => m.Id == message);
    }

    [Fact]
    public async Task A_step_back_or_a_cancelled_order_takes_the_waiting_email_back_and_the_stage_can_announce_itself_again()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        await MoveAsync(owner, id, 1);
        await MoveAsync(owner, id, 2);
        await MoveAsync(owner, id, 1);
        Assert.Equal("cancelled:email", await StatusAsync(id, "tracking-quality"));
        Assert.Equal("queued:email", await StatusAsync(id, "tracking-production"));
        _clock.Advance(TimeSpan.FromSeconds(10));
        await MoveAsync(owner, id, 2);
        Assert.Equal("cancelled:email,queued:email", await StatusAsync(id, "tracking-quality"));

        var cancel = await OrdersApi.CancelAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)));
        Assert.True(cancel.IsSuccessStatusCode, await cancel.Content.ReadAsStringAsync());
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE subject_id = '{id}' AND status = 'queued'"));
    }

    [Fact]
    public async Task A_visit_moved_while_its_email_waits_sends_only_the_new_time()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        await MoveAsync(owner, id, 3);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, team, OperationsApi.WorkDay(2), "pm"));
        _clock.Advance(TimeSpan.FromSeconds(10));
        var moved = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}", OperationsApi.Etag(job), OperationsApi.JobBody(id, team, OperationsApi.WorkDay(5), "pm", address: "عنوان"));
        Assert.True(moved.IsSuccessStatusCode, await moved.Content.ReadAsStringAsync());
        Assert.Equal("cancelled:email,queued:email", await StatusAsync(id, "tracking-delivery"));
    }

    [Fact]
    public async Task Without_an_email_the_new_stages_stay_quiet_and_ready_is_still_a_whatsapp_message_by_hand()
    {
        var (host, owner, id) = await StartAsync(withEmail: false);
        using var h = host;
        using var o = owner;
        await MoveAsync(owner, id, 1);
        await MoveAsync(owner, id, 3);
        Assert.Equal(string.Empty, await StatusAsync(id, "tracking-production"));
        Assert.Equal("queued:manual", await StatusAsync(id, "tracking-ready"));

        var preview = await PreviewAsync(owner, id, 4);
        Assert.Equal("manual", preview.GetProperty("channel").GetString());
        Assert.False(preview.GetProperty("sendByDefault").GetBoolean());
    }

    [Fact]
    public async Task The_preview_shows_the_email_and_adds_nothing()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        var preview = await PreviewAsync(owner, id, 1);
        Assert.Equal("ready", preview.GetProperty("status").GetString());
        Assert.True(preview.GetProperty("sendByDefault").GetBoolean());
        Assert.Equal(Address, preview.GetProperty("toEmail").GetString());
        Assert.Equal(5, preview.GetProperty("holdMinutes").GetInt32());
        Assert.Contains("أبوابك قيد التصنيع", WebUtility.HtmlDecode(preview.GetProperty("html").GetString()), StringComparison.Ordinal);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages"));

        Assert.Equal("none", (await PreviewAsync(owner, id, 0)).GetProperty("status").GetString());
        await MoveAsync(owner, id, 1);
        await MoveAsync(owner, id, 0);
        await MoveAsync(owner, id, 1);
        Assert.Equal("none", (await PreviewAsync(owner, id, 1)).GetProperty("status").GetString());
        using var viewer = AftersalesApi.ClientWith(factory, "orders.view");
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(PreviewUrl(id, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(PreviewUrl(Guid.NewGuid(), 1))).StatusCode);
    }

    [Fact]
    public async Task An_email_written_by_the_office_uses_its_own_subject_and_is_refused_without_an_address()
    {
        var (host, owner, id) = await StartAsync();
        using var h = host;
        using var o = owner;
        object Body(string email) => new
        {
            templateCode = "general", to = new { name = "علي", phone = "99123456", email }, vars = new { text = "نحتاج تأكيد لون المقابض" }, channel = "email", emailSubject = "لون المقابض", subjectType = "order", subjectId = id,
        };
        var sent = await MessagingApi.PostMessageAsync(owner, Body(Address));
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        await host.Services.GetRequiredService<OutboundMessageSender>().TickAsync(CancellationToken.None);
        Assert.Equal("لون المقابض", Assert.Single(_email.Sent).Subject);

        var refused = await MessagingApi.PostMessageAsync(owner, Body(string.Empty));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("Message.EmailUnavailable", await AftersalesApi.CodeOf(refused));
    }

    [Fact]
    public async Task Converting_a_quote_gives_a_known_customer_without_an_email_the_one_on_the_quote()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        var quoteId = SalesApi.IdOf(quote);
        var customer = Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1);
        var before = await factory.ScalarAsync($"SELECT coalesce(email, '') FROM crm.customers WHERE id = '{customer}'");
        await factory.ExecuteAsync($"UPDATE crm.customers SET email = NULL WHERE id = '{customer}'; UPDATE sales.quotes SET email = '{Address}', phone = (SELECT phone FROM crm.customers WHERE id = '{customer}') WHERE id = '{quoteId}'");
        try
        {
            var converted = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{quoteId}/convert", $"\"{await factory.ScalarAsync($"SELECT xmin FROM sales.quotes WHERE id = '{quoteId}'")}\"");
            Assert.True(converted.IsSuccessStatusCode, await converted.Content.ReadAsStringAsync());
            var order = (await IdentityApi.JsonAsync(converted)).GetProperty("orderId").GetGuid();
            Assert.Equal(Address, await factory.ScalarAsync($"SELECT c.email FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id WHERE o.id = '{order}'"));
        }
        finally
        {
            await factory.ExecuteAsync($"UPDATE crm.customers SET email = nullif('{before}', '') WHERE id = '{customer}'");
        }
    }

    [Fact]
    public async Task The_email_typed_on_the_tracking_page_is_kept_when_there_is_none_gets_the_link_and_never_replaces_one()
    {
        var (host, owner, id) = await StartAsync(withEmail: false);
        using var h = host;
        using var o = owner;
        using var visitor = factory.CreateBareClient(host);
        var no = await factory.ScalarAsync($"SELECT order_no FROM sales.orders WHERE id = '{id}'");
        var phone = await factory.ScalarAsync($"SELECT c.phone_digits FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id WHERE o.id = '{id}'");
        Task<string> EmailAsync() => factory.ScalarAsync($"SELECT coalesce(c.email, '') FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id WHERE o.id = '{id}'");

        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, no, "+965 1111 2222", email: Address)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TrackingApi.LookupAsync(visitor, no, phone, email: "not-an-email")).StatusCode);
        Assert.Equal("", await EmailAsync());

        Assert.Equal(HttpStatusCode.OK, (await TrackingApi.LookupAsync(visitor, no, phone, email: $" {Address} ")).StatusCode);
        Assert.Equal(Address, await EmailAsync());
        Assert.Equal("queued:email", await StatusAsync(id, "tracking-link"));

        Assert.Equal(HttpStatusCode.OK, (await TrackingApi.LookupAsync(visitor, no, phone, email: "someone-else@rawaq.test")).StatusCode);
        Assert.Equal(Address, await EmailAsync());
        Assert.Equal("queued:email", await StatusAsync(id, "tracking-link"));
    }

    [Fact]
    public async Task The_email_typed_for_a_request_without_one_is_kept_on_it_and_gets_the_reference()
    {
        using var host = MessagingHosts.Host(factory, _clock, email: _email);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var visitor = factory.CreateBareClient(host);
        var quoteId = SalesApi.IdOf(await SalesApi.QuoteByNoAsync(owner, "Q-0002"));
        var phone = await factory.ScalarAsync($"SELECT phone FROM sales.quotes WHERE id = '{quoteId}'");
        var before = await factory.ScalarAsync($"SELECT coalesce(email, '') FROM sales.quotes WHERE id = '{quoteId}'");
        await factory.ExecuteAsync($"UPDATE sales.quotes SET email = NULL, tracking_token = coalesce(tracking_token, md5(random()::text)) WHERE id = '{quoteId}'");
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await TrackingApi.LookupAsync(visitor, "Q-0002", phone, email: Address)).StatusCode);
            Assert.Equal(Address, await factory.ScalarAsync($"SELECT email FROM sales.quotes WHERE id = '{quoteId}'"));
            Assert.Equal("queued:email", await StatusAsync(quoteId, "tracking-quote-received"));
        }
        finally
        {
            await factory.ExecuteAsync($"UPDATE sales.quotes SET email = nullif('{before}', '') WHERE id = '{quoteId}'");
        }
    }

    private static string PreviewUrl(Guid id, int stage) => $"/api/v1/orders/{id}/tracking/stage-message/{stage}";

    private static async Task<System.Text.Json.JsonElement> PreviewAsync(HttpClient client, Guid id, int stage)
    {
        var response = await client.GetAsync(PreviewUrl(id, stage));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await IdentityApi.JsonAsync(response);
    }
}
