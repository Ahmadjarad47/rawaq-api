using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>S18.6 to S18.11: queueing a customer message, its states, who may act on it and the templates.</summary>
[Collection(ApiCollection.Name)]
public sealed class MessageTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMessagingAsync();

    public Task DisposeAsync() => factory.ResetMessagingAsync();

    private async Task<HttpClient> OwnerAsync() => await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    [Fact]
    public async Task S18_6_a_general_message_is_queued_manual_with_a_ready_wa_me_link()
    {
        var owner = await OwnerAsync();

        var response = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "9912 3456" }, vars = new { text = "طلبك جاهز & مميز" } });
        var body = await MessagingApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("manual", body.GetProperty("channel").GetString());
        Assert.Equal("queued", body.GetProperty("status").GetString());
        Assert.StartsWith("https://wa.me/96599123456?text=", body.GetProperty("waLink").GetString(), StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString("طلبك جاهز & مميز"), body.GetProperty("waLink").GetString(), StringComparison.Ordinal);
        Assert.Contains("طلبك جاهز & مميز", body.GetProperty("body").GetString(), StringComparison.Ordinal);
        Assert.Equal("96599123456", await factory.ScalarAsync("SELECT to_phone_digits FROM messaging.outbound_messages"));
        var id = body.GetProperty("id").GetString();
        var detail = await owner.GetAsync($"{MessagingApi.Messages}/{id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.NotNull(detail.Headers.ETag);
        var listResponse = await owner.GetAsync($"{MessagingApi.Messages}?status=queued&q=9912");
        Assert.True(listResponse.IsSuccessStatusCode, await listResponse.Content.ReadAsStringAsync());
        var list = await IdentityApi.JsonAsync(listResponse);
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        Assert.StartsWith("https://wa.me/", list.GetProperty("items")[0].GetProperty("waLink").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task S18_6_a_customer_can_be_the_recipient()
    {
        var owner = await OwnerAsync();
        var customerId = await factory.ScalarAsync("SELECT id FROM crm.customers ORDER BY name LIMIT 1");

        var response = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", customerId, vars = new { text = "مرحبا" } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(customerId, await factory.ScalarAsync("SELECT customer_id FROM messaging.outbound_messages"));
    }

    [Fact]
    public async Task S18_7_a_short_number_an_inactive_template_and_a_long_text_are_refused()
    {
        var owner = await OwnerAsync();

        var phone = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "12345" }, vars = new { text = "x" } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, phone.StatusCode);
        Assert.Equal("Message.InvalidPhone", await IdentityApi.CodeAsync(phone));

        var tooLong = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "99123456" }, vars = new { text = new string('م', 1200) } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLong.StatusCode);
        Assert.Equal("Message.TooLong", await IdentityApi.CodeAsync(tooLong));

        var unknown = await MessagingApi.PostMessageAsync(owner, new { templateCode = "nope", to = new { name = "علي", phone = "99123456" }, vars = new { } });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        await factory.ExecuteAsync("UPDATE messaging.message_templates SET active = false WHERE code = 'general'");
        await MessagingApi.EvictTemplatesAsync(factory);
        var inactive = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "99123456" }, vars = new { text = "x" } });
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        Assert.Equal("Message.TemplateInactive", await IdentityApi.CodeAsync(inactive));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages"));
    }

    [Fact]
    public async Task S18_8_sent_moves_a_queued_message_once_and_retry_needs_a_failed_one()
    {
        var owner = await OwnerAsync();
        var created = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "99123456" }, vars = new { text = "x" } });
        var id = (await MessagingApi.JsonAsync(created)).GetProperty("id").GetGuid();

        var sent = await MessagingApi.ActAsync(owner, id, "sent", created.Headers.ETag!.ToString());
        var detail = await MessagingApi.JsonAsync(sent);
        var again = await MessagingApi.ActAsync(owner, id, "sent", sent.Headers.ETag!.ToString());
        var retry = await MessagingApi.ActAsync(owner, id, "retry", sent.Headers.ETag!.ToString());

        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.Equal("sent", detail.GetProperty("status").GetString());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, detail.GetProperty("sentAt").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Message.InvalidTransition", await IdentityApi.CodeAsync(again));
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        var noMatch = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{MessagingApi.Messages}/{id}/sent", null);
        Assert.Equal((HttpStatusCode)428, noMatch.StatusCode);
    }

    [Fact]
    public async Task S18_8_cancel_works_on_queued_and_a_failed_message_can_be_retried_or_sent_by_hand()
    {
        var owner = await OwnerAsync();
        var first = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "99123456" }, vars = new { text = "x" } });
        var cancelled = await MessagingApi.ActAsync(owner, (await MessagingApi.JsonAsync(first)).GetProperty("id").GetGuid(), "cancel", first.Headers.ETag!.ToString());
        Assert.Equal("cancelled", (await MessagingApi.JsonAsync(cancelled)).GetProperty("status").GetString());

        var second = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "99123457" }, vars = new { text = "y" } });
        var id = (await MessagingApi.JsonAsync(second)).GetProperty("id").GetGuid();
        await factory.ExecuteAsync($"UPDATE messaging.outbound_messages SET status = 'failed', attempts = 3, last_error = 'x' WHERE id = '{id}'");
        var etag = await IdentityApi.EtagAsync(owner, $"{MessagingApi.Messages}/{id}");
        var retried = await MessagingApi.ActAsync(owner, id, "retry", etag);
        var retriedBody = await MessagingApi.JsonAsync(retried);
        Assert.Equal("queued", retriedBody.GetProperty("status").GetString());
        Assert.Equal(0, retriedBody.GetProperty("attempts").GetInt32());

        await factory.ExecuteAsync($"UPDATE messaging.outbound_messages SET status = 'failed' WHERE id = '{id}'");
        var viaHand = await MessagingApi.ActAsync(owner, id, "sent", await IdentityApi.EtagAsync(owner, $"{MessagingApi.Messages}/{id}"));
        Assert.Equal("sent", (await MessagingApi.JsonAsync(viaHand)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task S18_9_the_subject_permission_the_owner_of_the_message_and_customers_edit_may_act_others_get_403()
    {
        var owner = await OwnerAsync();
        var quoteSubject = Guid.NewGuid();
        var withQuotes = Guid.NewGuid();
        var nobody = Guid.NewGuid();
        var author = Guid.NewGuid();
        factory.Permissions.Grant(withQuotes, "quotes.edit");
        using var quotesClient = factory.ClientFor(withQuotes);
        using var nobodyClient = factory.ClientFor(nobody);
        using var authorClient = factory.ClientFor(author);

        await MessagingApi.QueueAsync(factory.Services, MessagingApi.General(subjectType: "quote", subjectId: quoteSubject, dedupe: "q1"));
        var id = await MessagingApi.OnlyMessageIdAsync(factory);
        var etag = await IdentityApi.EtagAsync(owner, $"{MessagingApi.Messages}/{id}");

        var denied = await MessagingApi.ActAsync(nobodyClient, id, "sent", etag);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var allowed = await MessagingApi.ActAsync(quotesClient, id, "sent", etag);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        // The one who queued it needs no permission at all (the quote reminder button of a sales employee).
        await MessagingApi.QueueAsync(factory.Services, MessagingApi.General(phone: "99123457", dedupe: "q2"));
        var second = await MessagingApi.OnlyMessageIdAsync(factory);
        await factory.ExecuteAsync($"UPDATE messaging.outbound_messages SET queued_by = '{author}' WHERE id = '{second}'");
        var secondEtag = await IdentityApi.EtagAsync(owner, $"{MessagingApi.Messages}/{second}");
        Assert.Equal(HttpStatusCode.Forbidden, (await MessagingApi.ActAsync(nobodyClient, second, "cancel", secondEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await MessagingApi.ActAsync(authorClient, second, "cancel", secondEtag)).StatusCode);

        var post = await MessagingApi.PostMessageAsync(nobodyClient, new { templateCode = "general", to = new { name = "علي", phone = "99123456" }, vars = new { text = "x" } });
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
    }

    [Fact]
    public async Task S18_10_an_unknown_variable_is_refused_and_a_valid_text_changes_new_messages_only()
    {
        var owner = await OwnerAsync();
        var list = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/message-templates"));
        var general = list.EnumerateArray().Single(t => t.GetProperty("code").GetString() == "general");
        var etag = $"\"{general.GetProperty("version").GetUInt32()}\"";
        await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "علي", phone = "99123456" }, vars = new { text = "x" } });

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/message-templates/general", etag,
            new { bodyAr = "مرحبا {customerName} {foo}", bodyEn = "Hello {customerName}", active = true });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal("MessageTemplate.Invalid", problem.GetProperty("code").GetString());
        Assert.Contains("unknownVariable:foo", problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));

        var good = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/message-templates/general", etag,
            new { bodyAr = "أهلاً {customerName}: {text}", bodyEn = "Hi {customerName}: {text}", active = true });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "سعد", phone = "99123457" }, vars = new { text = "y" } });

        var bodies = await factory.ScalarAsync("SELECT string_agg(body, '|' ORDER BY queued_at) FROM messaging.outbound_messages");
        Assert.StartsWith("مرحبا علي, x".Replace(", ", "، ", StringComparison.Ordinal), bodies, StringComparison.Ordinal);
        Assert.EndsWith("أهلاً سعد: y", bodies, StringComparison.Ordinal);
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/message-templates/general", etag, new { bodyAr = "a", bodyEn = "b", active = true });
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);

        var preview = await owner.PostAsJsonAsync("/api/v1/message-templates/general/preview", new { lang = "en", vars = new { text = "Ready" } });
        var previewBody = await IdentityApi.JsonAsync(preview);
        Assert.Contains("Hi Ahmad: Ready", previewBody.GetProperty("body").GetString(), StringComparison.Ordinal);
        var draft = await IdentityApi.JsonAsync(await owner.PostAsJsonAsync("/api/v1/message-templates/general/preview", new { lang = "ar", bodyAr = "تجربة {text}" }));
        Assert.Equal("تجربة ‹text›", draft.GetProperty("body").GetString());
    }

    [Fact]
    public async Task S18_11_start_up_adds_the_missing_templates_and_keeps_an_edited_one()
    {
        await factory.ExecuteAsync("UPDATE messaging.message_templates SET body_ar = 'نص معدّل {summary}' WHERE code = 'digest-email'; DELETE FROM messaging.message_templates WHERE code = 'general'");
        var all = factory.Services.GetServices<IMessageTemplateSource>().SelectMany(s => s.Templates).Select(t => t.Code).Distinct().Count();
        Assert.Equal(all - 1, await factory.CountAsync("SELECT count(*) FROM messaging.message_templates")); // every part's templates but the deleted one

        await factory.Services.SeedMessagingAsync();

        Assert.Equal(all, await factory.CountAsync("SELECT count(*) FROM messaging.message_templates"));
        Assert.Equal("نص معدّل {summary}", await factory.ScalarAsync("SELECT body_ar FROM messaging.message_templates WHERE code = 'digest-email'"));
        Assert.Equal("مرحبا {customerName}، {text} — {companyName}", await factory.ScalarAsync("SELECT body_ar FROM messaging.message_templates WHERE code = 'general'"));
    }

    [Fact]
    public async Task The_messenger_dedupes_by_key_and_returns_the_old_message()
    {
        var first = await MessagingApi.QueueAsync(factory.Services, MessagingApi.General(dedupe: "same"));
        var second = await MessagingApi.QueueAsync(factory.Services, MessagingApi.General(dedupe: "same"));
        var noPhone = await MessagingApi.QueueAsync(factory.Services, MessagingApi.General(phone: "123"));

        Assert.Equal(QueueOutcome.Queued, first.Outcome);
        Assert.Equal(QueueOutcome.Duplicate, second.Outcome);
        Assert.Equal(first.MessageId, second.MessageId);
        Assert.Equal(first.WaLink, second.WaLink);
        Assert.Equal(QueueOutcome.NoRecipient, noPhone.Outcome);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages"));
    }
}
