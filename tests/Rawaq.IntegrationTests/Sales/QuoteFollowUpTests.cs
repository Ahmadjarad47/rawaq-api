using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.MasterData;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using static Rawaq.IntegrationTests.Sales.QuoteFollowUpApi;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S22.1 to S22.12, S22.15 and S22.17 to S22.20: the validity and follow-up of a quote, the contact log, the loss reason, the reminder and the quote settings.</summary>
[Collection(ApiCollection.Name)]
public sealed class QuoteFollowUpTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetQuoteFollowUpAsync();

    public Task DisposeAsync() => factory.ResetQuoteFollowUpAsync();

    private Task<HttpClient> OwnerAsync() => factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    private static Guid Id(JsonElement quote) => quote.GetProperty("id").GetGuid();

    [Fact]
    public async Task S22_1_a_new_quote_from_the_site_holds_14_days_and_has_a_follow_up_after_2()
    {
        using var visitor = factory.CreateBareClient();
        var posted = await SalesApi.PostAsync(visitor, SalesApi.Contact());
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        using var owner = await OwnerAsync();

        var quote = await DetailAsync(owner, (await posted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        Assert.Equal(Day(14), quote.GetProperty("validUntil").GetString());
        Assert.Equal(Day(2), quote.GetProperty("followUpAt").GetString());
        Assert.False(quote.GetProperty("expired").GetBoolean());
        Assert.Equal(0, quote.GetProperty("remindersSent").GetInt32());
        Assert.Equal(JsonValueKind.Null, quote.GetProperty("lastContactAt").ValueKind);
        // the "we have your message" text that went out by itself is part of the history
        Assert.Single(quote.GetProperty("messages").EnumerateArray());
    }

    [Fact]
    public async Task S22_2_a_contact_log_on_a_new_quote_makes_it_contacted_sets_the_dates_and_writes_an_activity_line()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0001"));
        await factory.ExecuteAsync($"UPDATE sales.quotes SET follow_up_at = '{Day(0)}' WHERE id = '{id}'");

        var response = await ContactLogAsync(owner, id, "اتصلت وطلب مهلة");
        var quote = await OkAsync(response);

        Assert.Equal("contacted", quote.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, quote.GetProperty("lastContactAt").ValueKind);
        Assert.Equal(Day(2), quote.GetProperty("followUpAt").GetString());
        Assert.Equal($"\"{quote.GetProperty("version").GetUInt32()}\"", response.Headers.ETag!.ToString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'quote' AND text LIKE 'تواصل مع%Q-0001%اتصلت وطلب مهلة'"));
    }

    [Fact]
    public async Task S22_2b_the_next_follow_up_is_the_one_sent()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0001"));

        var quote = await OkAsync(await ContactLogAsync(owner, id, nextFollowUp: Day(10)));

        Assert.Equal(Day(10), quote.GetProperty("followUpAt").GetString());
    }

    [Fact]
    public async Task S22_3_a_next_follow_up_too_far_is_400_and_a_closed_quote_is_409()
    {
        using var owner = await OwnerAsync();
        var open = Id(await DetailAsync(owner, "Q-0001"));
        var converted = Id(await DetailAsync(owner, "Q-0002"));
        await OkAsync(await ConvertAsync(owner, converted));

        var far = await ContactLogAsync(owner, open, nextFollowUp: Day(100));
        var past = await ContactLogAsync(owner, open, nextFollowUp: Day(-1));
        var longNote = await ContactLogAsync(owner, open, new string('ن', 301));
        var closed = await ContactLogAsync(owner, converted, "متأخر");

        Assert.Equal(HttpStatusCode.BadRequest, far.StatusCode);
        Assert.Equal(["nextFollowUp"], FailedRules(await IdentityApi.JsonAsync(far)));
        Assert.Equal(["nextFollowUp"], FailedRules(await IdentityApi.JsonAsync(past)));
        Assert.Equal(["note"], FailedRules(await IdentityApi.JsonAsync(longNote)));
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        Assert.Equal("Quote.Closed", await IdentityApi.CodeAsync(closed));
        Assert.Equal("new", (await DetailAsync(owner, open)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task S22_4_a_loss_needs_an_active_reason_and_clears_the_follow_up()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));

        var none = await StatusAsync(owner, id, "lost");
        var blank = await StatusAsync(owner, id, "lost", "  ");
        var unknown = await StatusAsync(owner, id, "lost", "no-such-reason");
        await factory.ExecuteAsync("UPDATE masterdata.lookups SET active = false WHERE kind = 'lost-reason' AND code = 'other'");
        await factory.Services.InvalidateAsync("master-data", "lookups");
        var off = await StatusAsync(owner, id, "lost", "other");
        var lost = await StatusAsync(owner, id, "lost", "price", "السعر أعلى من المنافس");
        var quote = await OkAsync(lost);

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal("Quote.LostReasonRequired", await IdentityApi.CodeAsync(none));
        Assert.Equal("Quote.LostReasonRequired", await IdentityApi.CodeAsync(blank));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Quote.LostReasonUnknown", await IdentityApi.CodeAsync(unknown));
        Assert.Equal("Quote.LostReasonUnknown", await IdentityApi.CodeAsync(off));
        Assert.Equal("lost", quote.GetProperty("status").GetString());
        Assert.Equal("price", quote.GetProperty("lostReason").GetString());
        Assert.Equal("السعر أعلى من المنافس", quote.GetProperty("lostNote").GetString());
        Assert.Equal(JsonValueKind.Null, quote.GetProperty("followUpAt").ValueKind);
    }

    [Fact]
    public async Task S22_5_reopening_a_lost_quote_clears_the_reason_and_sets_a_new_follow_up()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        await OkAsync(await StatusAsync(owner, id, "lost", "competitor"));

        var quote = await OkAsync(await StatusAsync(owner, id, "contacted"));

        Assert.Equal("contacted", quote.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, quote.GetProperty("lostReason").ValueKind);
        Assert.Equal(JsonValueKind.Null, quote.GetProperty("lostNote").ValueKind);
        Assert.Equal(Day(2), quote.GetProperty("followUpAt").GetString());
    }

    [Fact]
    public async Task S22_6_the_follow_up_edit_checks_the_validity_extends_an_expired_quote_and_keeps_an_absent_field()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        var follow = (await DetailAsync(owner, id)).GetProperty("followUpAt").GetString();
        await factory.ExecuteAsync($"UPDATE sales.quotes SET valid_until = '{Day(-5)}' WHERE id = '{id}'");

        var before = await FollowUpAsync(owner, id, new() { ["validUntil"] = Day(-30) });
        var tooFar = await FollowUpAsync(owner, id, new() { ["validUntil"] = Day(400), ["followUpAt"] = Day(91) });
        Assert.True((await DetailAsync(owner, id)).GetProperty("expired").GetBoolean());
        var extended = await OkAsync(await FollowUpAsync(owner, id, new() { ["validUntil"] = Day(7) }));
        var cleared = await OkAsync(await FollowUpAsync(owner, id, new() { ["followUpAt"] = null }));
        var moved = await OkAsync(await FollowUpAsync(owner, id, new() { ["followUpAt"] = Day(20) }));

        Assert.Equal(HttpStatusCode.BadRequest, before.StatusCode);
        Assert.Equal(["validUntil"], FailedRules(await IdentityApi.JsonAsync(before)));
        Assert.Equal(["followUpAt", "validUntil"], FailedRules(await IdentityApi.JsonAsync(tooFar)));
        Assert.False(extended.GetProperty("expired").GetBoolean());
        Assert.Equal(Day(7), extended.GetProperty("validUntil").GetString());
        Assert.Equal(follow, extended.GetProperty("followUpAt").GetString());
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("followUpAt").ValueKind);
        Assert.Equal(Day(7), cleared.GetProperty("validUntil").GetString());
        Assert.Equal(Day(20), moved.GetProperty("followUpAt").GetString());
    }

    [Fact]
    public async Task S22_6b_a_follow_up_edit_on_a_closed_quote_is_409_and_without_the_etag_428()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        await OkAsync(await StatusAsync(owner, id, "lost", "other"));

        var closed = await FollowUpAsync(owner, id, new() { ["followUpAt"] = Day(3) });
        var noEtag = await IdentityApi.SendAsync(owner, HttpMethod.Patch, Url(id, "follow-up"), null, new { followUpAt = Day(3) });

        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        Assert.Equal("Quote.Closed", await IdentityApi.CodeAsync(closed));
        Assert.Equal(HttpStatusCode.PreconditionRequired, noEtag.StatusCode);
    }

    [Fact]
    public async Task S22_9_a_reminder_queues_a_manual_message_with_the_number_and_the_total_and_counts_it()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        var follow = (await DetailAsync(owner, id)).GetProperty("followUpAt").GetString();

        var response = await RemindAsync(owner, id);
        var reminder = await OkAsync(response);
        var quote = await DetailAsync(owner, id);

        Assert.Equal("manual", reminder.GetProperty("channel").GetString());
        Assert.Equal("queued", reminder.GetProperty("status").GetString());
        Assert.Equal(1, reminder.GetProperty("remindersSent").GetInt32());
        var link = Uri.UnescapeDataString(reminder.GetProperty("waLink").GetString()!);
        Assert.Contains("https://wa.me/96599771020", link, StringComparison.Ordinal);
        Assert.Contains("Q-0002", link, StringComparison.Ordinal);
        Assert.Contains("856.000", link, StringComparison.Ordinal);
        Assert.Contains(Day(11), link, StringComparison.Ordinal);
        Assert.Equal(1, quote.GetProperty("remindersSent").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, quote.GetProperty("lastContactAt").ValueKind);
        Assert.Equal(follow, quote.GetProperty("followUpAt").GetString());
        var message = Assert.Single(quote.GetProperty("messages").EnumerateArray());
        Assert.Equal(reminder.GetProperty("messageId").GetGuid(), message.GetProperty("id").GetGuid());
        Assert.Equal("quote", await factory.ScalarAsync($"SELECT subject_type FROM messaging.outbound_messages WHERE id = '{reminder.GetProperty("messageId").GetGuid()}'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'quote' AND text LIKE 'تذكير واتساب Q-0002'"));
    }

    [Fact]
    public async Task S22_9b_the_language_of_the_request_picks_the_text()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));

        var reminder = await OkAsync(await RemindAsync(owner, id, "en"));

        Assert.Contains("a reminder of quote Q-0002", Uri.UnescapeDataString(reminder.GetProperty("waLink").GetString()!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task S22_10_a_reminder_past_the_limit_is_409_and_so_is_one_on_a_closed_quote()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        var lostId = Id(await DetailAsync(owner, "Q-0001"));
        await OkAsync(await StatusAsync(owner, lostId, "lost", "other"));

        await OkAsync(await RemindAsync(owner, id));
        await OkAsync(await RemindAsync(owner, id));
        var third = await RemindAsync(owner, id);
        var closed = await RemindAsync(owner, lostId);

        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("Quote.ReminderLimit", await IdentityApi.CodeAsync(third));
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        Assert.Equal("Quote.Closed", await IdentityApi.CodeAsync(closed));
        Assert.Equal(2, (await DetailAsync(owner, id)).GetProperty("remindersSent").GetInt32());
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE subject_type = 'quote'"));
    }

    [Fact]
    public async Task A_contact_message_is_not_an_offer_no_reminder_never_expired_and_the_received_mail_is_in_its_history()
    {
        using var owner = await OwnerAsync();
        using var visitor = factory.CreateBareClient();
        var posted = await SalesApi.PostAsync(visitor, SalesApi.Contact());
        var id = (await posted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await factory.ExecuteAsync($"UPDATE sales.quotes SET valid_until = '{Day(-1)}' WHERE id = '{id}'");
        await factory.Services.InvalidateAsync("quotes");

        var reminder = await RemindAsync(owner, id);
        var detail = await DetailAsync(owner, id);
        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");
        var expired = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes?followUp=expired");

        Assert.Equal(HttpStatusCode.Conflict, reminder.StatusCode);
        Assert.Equal("Quote.InquiryReminder", await IdentityApi.CodeAsync(reminder));
        Assert.False(detail.GetProperty("expired").GetBoolean());
        Assert.Single(detail.GetProperty("messages").EnumerateArray());
        Assert.Equal(0, counts.GetProperty("expired").GetInt32());
        Assert.Equal(0, expired.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S22_11_a_switched_off_template_is_409_and_the_counter_stays()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        await factory.ExecuteAsync("UPDATE messaging.message_templates SET active = false WHERE code = 'quote-reminder'");
        await factory.Services.InvalidateAsync("message-templates");

        var response = await RemindAsync(owner, id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Message.TemplateInactive", await IdentityApi.CodeAsync(response));
        Assert.Equal(0, (await DetailAsync(owner, id)).GetProperty("remindersSent").GetInt32());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages"));
    }

    [Fact]
    public async Task S22_11b_a_quote_without_a_usable_phone_is_422()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        await factory.ExecuteAsync($"UPDATE sales.quotes SET phone = '+965 1234 5678 9012 3456' WHERE id = '{id}'");

        var response = await RemindAsync(owner, id);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Message.InvalidPhone", await IdentityApi.CodeAsync(response));
    }

    [Fact]
    public async Task S22_12_an_employee_with_quotes_edit_only_sends_a_reminder_and_marks_it_sent()
    {
        var staff = Guid.CreateVersion7();
        factory.Permissions.Grant(staff, "quotes.edit");
        using var client = factory.ClientFor(staff);
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));

        var reminder = await OkAsync(await IdentityApi.SendAsync(client, HttpMethod.Post, Url(id, "remind"), await IdentityApi.EtagAsync(owner, Url(id)), new { lang = (string?)null }));
        var messageUrl = $"/api/v1/messages/{reminder.GetProperty("messageId").GetGuid()}";
        var sent = await IdentityApi.SendAsync(client, HttpMethod.Post, messageUrl + "/sent", await IdentityApi.EtagAsync(owner, messageUrl));

        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.Equal("sent", (await IdentityApi.JsonAsync(sent)).GetProperty("status").GetString());
        Assert.Equal("sent", (await DetailAsync(owner, id)).GetProperty("messages")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task S22_15_converting_an_expired_quote_is_allowed_and_warns_and_clears_the_follow_up()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0002"));
        await factory.ExecuteAsync($"UPDATE sales.quotes SET valid_until = '{Day(-3)}' WHERE id = '{id}'");

        var converted = await OkAsync(await ConvertAsync(owner, id));
        var quote = await DetailAsync(owner, id);

        Assert.True(converted.GetProperty("wasExpired").GetBoolean());
        Assert.Equal("converted", quote.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, quote.GetProperty("followUpAt").ValueKind);
        Assert.False(quote.GetProperty("expired").GetBoolean());
    }

    [Fact]
    public async Task S22_15b_an_open_quote_in_time_converts_without_the_warning()
    {
        using var owner = await OwnerAsync();

        var converted = await OkAsync(await ConvertAsync(owner, Id(await DetailAsync(owner, "Q-0002"))));

        Assert.False(converted.GetProperty("wasExpired").GetBoolean());
    }

    [Fact]
    public async Task S22_17_the_quote_settings_are_validated_and_only_new_quotes_take_the_new_validity()
    {
        using var owner = await OwnerAsync();
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");
        var body = new { quoteValidDays = 30, quoteFollowupDays = 2, quoteExpiringDays = 3, quoteReminderMax = 2 };
        var oldValid = (await DetailAsync(owner, "Q-0001")).GetProperty("validUntil").GetString();

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/quotes", etag, body with { quoteValidDays = 0 });
        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/quotes", null, body);
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/quotes", "\"1\"", body);
        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/quotes", etag, body);
        using var visitor = factory.CreateBareClient();
        var posted = await SalesApi.PostAsync(visitor, SalesApi.Contact());
        var fresh = await DetailAsync(owner, (await posted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(["quoteValidDays"], FailedRules(await IdentityApi.JsonAsync(bad)));
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var quotes = (await IdentityApi.JsonAsync(ok)).GetProperty("quotes");
        Assert.Equal(30, quotes.GetProperty("validDays").GetInt32());
        Assert.Equal(3, quotes.GetProperty("expiringDays").GetInt32());
        Assert.Equal(Day(30), fresh.GetProperty("validUntil").GetString());
        Assert.Equal(oldValid, (await DetailAsync(owner, "Q-0001")).GetProperty("validUntil").GetString());
        Assert.Equal(30, (await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/settings"))).GetProperty("quotes").GetProperty("validDays").GetInt32());
    }

    [Fact]
    public async Task S22_17b_each_range_is_named_in_the_failed_rules()
    {
        using var owner = await OwnerAsync();
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var all = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/quotes", etag, new { quoteValidDays = 91, quoteFollowupDays = 31, quoteExpiringDays = 15, quoteReminderMax = 6 });

        var problem = await IdentityApi.JsonAsync(all);
        Assert.Equal("Settings.QuotesInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["quoteValidDays", "quoteFollowupDays", "quoteExpiringDays", "quoteReminderMax"], FailedRules(problem));
    }

    [Fact]
    public async Task S22_18_a_reason_that_a_lost_quote_gave_cannot_be_deleted()
    {
        using var owner = await OwnerAsync();
        await OkAsync(await StatusAsync(owner, Id(await DetailAsync(owner, "Q-0001")), "lost", "price"));
        var price = await MasterDataApi.LookupAsync(owner, "lost-reason", "price");
        var unused = await MasterDataApi.LookupAsync(owner, "lost-reason", "design");

        var delete = await MasterDataApi.DeleteLookupAsync(owner, price);
        var problem = await IdentityApi.JsonAsync(delete);
        var free = await MasterDataApi.DeleteLookupAsync(owner, unused);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Lookup.InUse", problem.GetProperty("code").GetString());
        var usage = Assert.Single(problem.GetProperty("usage").EnumerateArray());
        Assert.Equal("quotes", usage.GetProperty("source").GetString());
        Assert.Equal(1, usage.GetProperty("n").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, free.StatusCode);
    }

    [Fact]
    public async Task S22_18b_the_lost_reasons_are_seeded_and_stay_out_of_the_public_bundle()
    {
        using var owner = await OwnerAsync();
        using var visitor = factory.CreateBareClient();

        var reasons = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=lost-reason")).EnumerateArray().ToList();
        var bundle = await visitor.GetFromJsonAsync<JsonElement>("/api/v1/public/master-data");

        Assert.Equal(["price", "lead-time", "competitor", "no-response", "changed-mind", "design", "other"], reasons.Select(r => r.GetProperty("code").GetString()!).ToArray());
        Assert.All(reasons, r => Assert.True(r.GetProperty("active").GetBoolean()));
        Assert.False(bundle.GetProperty("lookups").TryGetProperty("lost-reason", out _));
    }

    [Fact]
    public async Task S22_20_without_quotes_edit_every_follow_up_write_is_403_and_without_a_sign_in_401()
    {
        var viewer = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "quotes.view");
        using var client = factory.ClientFor(viewer);
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0001"));
        var etag = await IdentityApi.EtagAsync(owner, Url(id));
        using var anonymous = factory.CreateBareClient();

        var responses = new[]
        {
            await IdentityApi.SendAsync(client, HttpMethod.Post, Url(id, "contact-log"), etag, new { note = "x" }),
            await IdentityApi.SendAsync(client, HttpMethod.Patch, Url(id, "follow-up"), etag, new { followUpAt = Day(3) }),
            await IdentityApi.SendAsync(client, HttpMethod.Post, Url(id, "remind"), etag, new { }),
            await IdentityApi.SendAsync(client, HttpMethod.Patch, Url(id, "status"), etag, new { status = "lost", lostReason = "price" }),
            await IdentityApi.SendAsync(client, HttpMethod.Put, "/api/v1/settings/quotes", etag, new { quoteValidDays = 14, quoteFollowupDays = 2, quoteExpiringDays = 3, quoteReminderMax = 2 }),
        };
        var unauthenticated = await IdentityApi.SendAsync(anonymous, HttpMethod.Post, Url(id, "contact-log"), etag, new { note = "x" });
        var reads = new[] { await client.GetAsync("/api/v1/quotes?followUp=due"), await client.GetAsync("/api/v1/quotes/counts"), await client.GetAsync("/api/v1/insights/quotes/win-loss") };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.All(reads, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal("new", (await DetailAsync(owner, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_follow_up_writes_audit_and_the_detail_read_is_for_quotes_view_only()
    {
        using var owner = await OwnerAsync();
        var id = Id(await DetailAsync(owner, "Q-0001"));

        await OkAsync(await ContactLogAsync(owner, id, "x"));
        await OkAsync(await FollowUpAsync(owner, id, new() { ["followUpAt"] = Day(5) }));

        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE entity = 'sales.quotes' AND action = 'quote.update'"));
        var nobody = Guid.CreateVersion7();
        using var none = factory.ClientFor(nobody);
        Assert.Equal(HttpStatusCode.Forbidden, (await none.GetAsync(Url(id))).StatusCode);
    }
}
