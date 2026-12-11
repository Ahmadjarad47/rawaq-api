using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using static Rawaq.IntegrationTests.Sales.QuoteFollowUpApi;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S22.7, S22.8, S22.13, S22.14 and S22.16: the list filters and counters, the daily task, the digest section and the win/loss report on the development data of part 22.</summary>
[Collection(ApiCollection.Name)]
public sealed class QuoteFollowUpReportTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetQuoteFollowUpAsync();

    public Task DisposeAsync() => factory.ResetQuoteFollowUpAsync();

    private Task<HttpClient> OwnerAsync() => factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    /// <summary>The development data: Q-0001 and Q-0002 of part 05 plus nine quotes (2 due, 2 expiring, 1 expired, 4 lost).</summary>
    private async Task SeedAsync()
    {
        await factory.Services.SeedQuoteFollowUpAsync();
        await factory.Services.InvalidateAsync("quotes", "reports", "activities");
    }

    private static async Task<JsonElement[]> ItemsAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/v1/quotes?pageSize=200&{query}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray()];
    }

    [Fact]
    public async Task S22_7_the_follow_up_filters_list_only_open_quotes_oldest_date_first_and_an_unknown_value_is_400()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();

        var due = await ItemsAsync(owner, "followUp=due");
        var expiring = await ItemsAsync(owner, "followUp=expiring");
        var expired = await ItemsAsync(owner, "followUp=expired");
        await factory.ExecuteAsync("UPDATE sales.quotes SET follow_up_at = NULL WHERE no = 'Q-0001'");
        await factory.Services.InvalidateAsync("quotes");
        var none = await ItemsAsync(owner, "followUp=none");
        var bad = await owner.GetAsync("/api/v1/quotes?followUp=x");

        Assert.Equal(3, due.Length);
        Assert.All(due, q => Assert.True(string.CompareOrdinal(q.GetProperty("followUpAt").GetString(), Day(0)) <= 0));
        Assert.All(due, q => Assert.Contains(q.GetProperty("status").GetString(), new[] { "new", "contacted" }));
        Assert.Equal(due.Select(q => q.GetProperty("followUpAt").GetString()!).Order(StringComparer.Ordinal).ToArray(), due.Select(q => q.GetProperty("followUpAt").GetString()!).ToArray());
        Assert.Equal(2, expiring.Length);
        Assert.Equal([Day(1), Day(2)], expiring.Select(q => q.GetProperty("validUntil").GetString()!).ToArray());
        var one = Assert.Single(expired);
        Assert.True(one.GetProperty("expired").GetBoolean());
        Assert.Contains(none, q => q.GetProperty("no").GetString() == "Q-0001");
        Assert.All(none, q => Assert.Equal(JsonValueKind.Null, q.GetProperty("followUpAt").ValueKind));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task S22_7b_a_row_carries_the_follow_up_fields_and_a_lost_quote_none_of_them()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();

        var lost = await ItemsAsync(owner, "status=lost");

        Assert.Equal(4, lost.Length);
        Assert.All(lost, q =>
        {
            Assert.Equal(JsonValueKind.Null, q.GetProperty("followUpAt").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, q.GetProperty("lostReason").ValueKind);
            Assert.False(q.GetProperty("expired").GetBoolean());
            Assert.Equal(0, q.GetProperty("remindersSent").GetInt32());
        });
        Assert.Equal(["competitor", "lead-time", "no-response", "price"], lost.Select(q => q.GetProperty("lostReason").GetString()!).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task S22_8_the_counters_on_the_development_data_are_3_due_2_expiring_and_1_expired()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();

        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");

        Assert.Equal(3, counts.GetProperty("followUpDue").GetInt32());
        Assert.Equal(2, counts.GetProperty("expiring").GetInt32());
        Assert.Equal(1, counts.GetProperty("expired").GetInt32());
        Assert.Equal(11, counts.GetProperty("all").GetInt32());
        Assert.Equal(4, counts.GetProperty("lost").GetInt32());
    }

    [Fact]
    public async Task S22_8b_the_counters_follow_the_expiring_window_of_the_settings()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/quotes", etag, new { quoteValidDays = 14, quoteFollowupDays = 2, quoteExpiringDays = 0, quoteReminderMax = 2 });
        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");
        var expiring = await ItemsAsync(owner, "followUp=expiring");

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(0, counts.GetProperty("expiring").GetInt32());
        Assert.Empty(expiring);
        Assert.Equal(1, counts.GetProperty("expired").GetInt32());
    }

    [Fact]
    public async Task S22_13_the_daily_task_adds_the_two_notifications_once_a_day_and_nothing_on_an_empty_base()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();

        var first = await owner.PostAsync("/api/v1/daily-tasks/quote-followup/run", null);
        var second = await owner.PostAsync("/api/v1/daily-tasks/quote-followup/run", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("done", (await IdentityApi.JsonAsync(first)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'quote-followup'"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'quote-followup' AND audience_permission = 'quotes.edit'"));
        var due = await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE dedupe_key LIKE 'quote-followup:%'");
        Assert.StartsWith("في 3 عروض بدها متابعة اليوم", due, StringComparison.Ordinal);
        Assert.Contains("Q-0002", due, StringComparison.Ordinal);
        Assert.Equal("warn", await factory.ScalarAsync("SELECT severity FROM messaging.notifications WHERE dedupe_key LIKE 'quote-followup:%'"));
        Assert.StartsWith("2 عروض بتنتهي", await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE dedupe_key LIKE 'quote-expiring:%'"), StringComparison.Ordinal);
        Assert.Equal("/admin/quotes?followUp=expiring", await factory.ScalarAsync("SELECT link FROM messaging.notifications WHERE dedupe_key LIKE 'quote-expiring:%'"));

        await factory.ExecuteAsync("TRUNCATE messaging.notifications, messaging.daily_job_runs CASCADE; TRUNCATE sales.quotes CASCADE;");
        var empty = await owner.PostAsync("/api/v1/daily-tasks/quote-followup/run", null);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'quote-followup'"));
    }

    [Fact]
    public async Task S22_13b_the_task_is_listed_with_the_others_and_an_employee_without_quotes_edit_does_not_see_the_notifications()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();
        await owner.PostAsync("/api/v1/daily-tasks/quote-followup/run", null);
        var plain = Guid.CreateVersion7();
        factory.Permissions.Grant(plain, "orders.view");
        var editor = Guid.CreateVersion7();
        factory.Permissions.Grant(editor, "quotes.edit");
        using var plainClient = factory.ClientFor(plain);
        using var editorClient = factory.ClientFor(editor);

        var tasks = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/daily-tasks")).GetProperty("tasks").EnumerateArray().Select(t => t.GetProperty("code").GetString()).ToList();
        var seenByEditor = await editorClient.GetFromJsonAsync<JsonElement>("/api/v1/notifications?pageSize=50");
        var seenByPlain = await plainClient.GetFromJsonAsync<JsonElement>("/api/v1/notifications?pageSize=50");

        Assert.Contains("quote-followup", tasks);
        Assert.Equal(2, seenByEditor.GetProperty("items").EnumerateArray().Count(n => n.GetProperty("kind").GetString() == "quote-followup"));
        Assert.Equal(0, seenByPlain.GetProperty("items").EnumerateArray().Count(n => n.GetProperty("kind").GetString() == "quote-followup"));
    }

    [Fact]
    public async Task S22_14_the_digest_has_the_quotes_section_with_the_numbers_and_no_new_quotes_section()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();

        var digest = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/digest"));
        var blocks = digest.GetProperty("blocks").EnumerateArray().ToList();
        var quotes = blocks.Single(b => b.GetProperty("code").GetString() == "quotes");

        Assert.DoesNotContain(blocks, b => b.GetProperty("code").GetString() == "new-quotes");
        Assert.Equal(
            ["Quotes to follow up: 3", "Expiring soon: 2", "Expired and still open: 1"],
            quotes.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("en").GetString()!).ToArray());
        Assert.Equal("عروض بدها متابعة: 3", quotes.GetProperty("lines")[0].GetProperty("ar").GetString());
        Assert.Equal("/admin/quotes?followUp=due", quotes.GetProperty("link").GetString());
        Assert.Equal("warn", quotes.GetProperty("severity").GetString());

        await factory.ExecuteAsync("TRUNCATE sales.quotes CASCADE");
        var quiet = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/digest"));
        Assert.DoesNotContain(quiet.GetProperty("blocks").EnumerateArray(), b => b.GetProperty("code").GetString() == "quotes");
    }

    [Fact]
    public async Task S22_16_the_win_loss_report_counts_the_cohort_by_reason_source_and_month()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();
        await OkAsync(await ConvertAsync(owner, SalesApi.IdOf(await SalesApi.QuoteByNoAsync(owner, "Q-0002"))));
        await factory.ExecuteAsync("UPDATE sales.quotes SET lost_reason = NULL WHERE lost_reason = 'no-response'");
        await factory.Services.InvalidateAsync("quotes", "reports");

        var report = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/quotes/win-loss"));
        var totals = report.GetProperty("totals");
        var reasons = report.GetProperty("byReason").EnumerateArray().ToList();
        var sources = report.GetProperty("bySource").EnumerateArray().ToDictionary(s => s.GetProperty("source").GetString()!);
        var months = report.GetProperty("byMonth").EnumerateArray().ToList();

        Assert.Equal(Day(0)[..8], report.GetProperty("to").GetString()![..8]);
        Assert.Equal(11, totals.GetProperty("created").GetInt32());
        Assert.Equal(1, totals.GetProperty("converted").GetInt32());
        Assert.Equal(4, totals.GetProperty("lost").GetInt32());
        Assert.Equal(6, totals.GetProperty("open").GetInt32());
        Assert.Equal(1, totals.GetProperty("expired").GetInt32());
        Assert.Equal(20.0m, totals.GetProperty("winRatePct").GetDecimal());
        Assert.Equal(856.000m, totals.GetProperty("convertedValue").GetDecimal());
        Assert.InRange(totals.GetProperty("avgDaysToConvert").GetDecimal(), 2.9m, 3.1m);
        Assert.Equal(4, reasons.Sum(r => r.GetProperty("count").GetInt32()));
        Assert.Contains(reasons, r => r.GetProperty("code").GetString() == "unknown" && r.GetProperty("count").GetInt32() == 1);
        var price = reasons.Single(r => r.GetProperty("code").GetString() == "price");
        Assert.Equal("السعر غالي", price.GetProperty("ar").GetString());
        Assert.Equal("Price too high", price.GetProperty("en").GetString());
        Assert.Equal(25.0m, price.GetProperty("pct").GetDecimal());
        Assert.Equal(100.0m, sources["configurator"].GetProperty("winRatePct").GetDecimal());
        Assert.Equal(0.0m, sources["contact"].GetProperty("winRatePct").GetDecimal());
        Assert.Equal(4, sources["contact"].GetProperty("lost").GetInt32());
        Assert.True(months.Count >= 7);
        Assert.Equal(11, months.Sum(m => m.GetProperty("created").GetInt32()));
        Assert.Equal(Day(0)[..7], months[^1].GetProperty("month").GetString());
    }

    [Fact]
    public async Task S22_16b_a_narrower_range_takes_only_the_quotes_created_in_it_and_a_long_or_reversed_one_is_400()
    {
        await SeedAsync();
        using var owner = await OwnerAsync();

        var narrow = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/insights/quotes/win-loss?from={Day(-30)}&to={Day(0)}"));
        var long800 = await owner.GetAsync($"/api/v1/insights/quotes/win-loss?from={Day(-800)}&to={Day(0)}");
        var reversed = await owner.GetAsync($"/api/v1/insights/quotes/win-loss?from={Day(0)}&to={Day(-5)}");

        Assert.Equal(8, narrow.GetProperty("totals").GetProperty("created").GetInt32());
        Assert.Equal(1, narrow.GetProperty("totals").GetProperty("lost").GetInt32());
        Assert.Equal(0.0m, narrow.GetProperty("totals").GetProperty("winRatePct").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, long800.StatusCode);
        Assert.Equal("Insights.InvalidRange", await IdentityApi.CodeAsync(long800));
        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
    }

    [Fact]
    public async Task S22_16c_an_empty_base_gives_zero_rates_and_no_division_by_zero()
    {
        using var owner = await OwnerAsync();
        await factory.ExecuteAsync("TRUNCATE sales.quotes CASCADE");
        await factory.Services.InvalidateAsync("quotes", "reports");

        var report = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/quotes/win-loss"));

        Assert.Equal(0, report.GetProperty("totals").GetProperty("created").GetInt32());
        Assert.Equal(0m, report.GetProperty("totals").GetProperty("winRatePct").GetDecimal());
        Assert.Equal(0m, report.GetProperty("totals").GetProperty("avgDaysToConvert").GetDecimal());
        Assert.Empty(report.GetProperty("byReason").EnumerateArray());
    }

    [Fact]
    public async Task The_development_seed_is_added_once()
    {
        await SeedAsync();
        await SeedAsync();

        Assert.Equal(11, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE status = 'lost' AND lost_reason IS NOT NULL"));
    }

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response) => await QuoteFollowUpApi.OkAsync(response);
}
