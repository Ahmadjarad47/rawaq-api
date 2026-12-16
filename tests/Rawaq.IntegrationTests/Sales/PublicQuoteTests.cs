using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S5.1 to S5.11: the anonymous quote request, server side pricing, validation, the bot trap, the rate limit, numbering and the event.</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicQuoteTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetSalesAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(HttpClient Owner, Guid Plain, Guid Glass)> SetupAsync()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        return (owner, await SalesApi.ProductIdAsync(owner, "wpc-plain-door"), await SalesApi.ProductIdAsync(owner, "wpc-glass-door"));
    }

    [Fact]
    public async Task S5_1_a_designer_quote_is_priced_by_the_server_with_the_size_factor_and_the_default_accessories()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, "oak", 100, 230, 2)]));
        var quote = await response.Content.ReadFromJsonAsync<JsonElement>();
        var line = quote.GetProperty("lines")[0];

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("Q-0003", quote.GetProperty("no").GetString());
        Assert.Equal("new", quote.GetProperty("status").GetString());
        Assert.Equal("configurator", quote.GetProperty("source").GetString());
        Assert.Equal(75.0m, line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(["handle", "hinges", "lock"], SalesApi.Codes(line).Order());
        Assert.Equal(186.000m, line.GetProperty("lineTotal").GetDecimal());
        Assert.Equal(186.000m, quote.GetProperty("total").GetDecimal());
        Assert.Equal("WPVC", line.GetProperty("type").GetString());
        Assert.Equal("plain", line.GetProperty("family").GetString());
        Assert.Equal("باب WPC سادة", line.GetProperty("productName").GetString());
        Assert.Equal(2, await factory.CountAsync("SELECT door_count FROM sales.quotes WHERE no = 'Q-0003'"));
        owner.Dispose();
    }

    [Fact]
    public async Task S5_2_a_door_smaller_than_the_default_size_costs_the_base_price()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, "white", 80, 200, 1, [])]));
        var line = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines")[0];

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(64m, line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(64m, line.GetProperty("lineTotal").GetDecimal());
        owner.Dispose();
    }

    [Fact]
    public async Task S5_3_prices_in_the_request_are_ignored_and_the_response_has_the_server_numbers()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();
        var line = SalesApi.Line(plain, "white", 90, 210, 1);
        line["unitPrice"] = 1;
        line["lineTotal"] = 1;
        line["accessories"] = new[] { new { id = "handle", price = 0 } };

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([line], clientTotal: 1m));
        var quote = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(64m, quote.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(82m, quote.GetProperty("total").GetDecimal());
        var prices = quote.GetProperty("lines")[0].GetProperty("accessories").EnumerateArray().Select(a => a.GetProperty("price").GetDecimal()).Order().ToList();
        Assert.Equal([4m, 6m, 8m], prices);
        owner.Dispose();
    }

    [Fact]
    public async Task S5_4_a_glass_only_accessory_is_refused_for_a_normal_door_and_accepted_for_the_glass_family()
    {
        var (owner, plain, glass) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var refused = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, accessoryIds: ["glass"])]));
        var unknown = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, accessoryIds: ["nope"])]));
        var accepted = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(glass, accessoryIds: ["glass"])]));
        var line = (await accepted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines")[0];

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("Quote.AccessoryNotAllowed", await IdentityApi.CodeAsync(refused));
        Assert.Equal("Quote.AccessoryNotAllowed", await IdentityApi.CodeAsync(unknown));
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        Assert.Equal(["glass"], SalesApi.Codes(line));
        Assert.Equal(133m, line.GetProperty("lineTotal").GetDecimal());
        owner.Dispose();
    }

    [Fact]
    public async Task S5_5_missing_accessory_ids_means_the_defaults_and_an_empty_list_means_none_and_repeats_are_dropped()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var defaults = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain)]));
        var none = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, accessoryIds: [])]));
        var repeated = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, accessoryIds: ["frame", "frame", "handle"])]));

        Assert.Equal(["handle", "hinges", "lock"], SalesApi.Codes((await defaults.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines")[0]).Order());
        Assert.Empty(SalesApi.Codes((await none.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines")[0]));
        var line = (await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines")[0];
        Assert.Equal(["frame", "handle"], SalesApi.Codes(line).Order());
        Assert.Equal(64m + 22m + 6m, line.GetProperty("lineTotal").GetDecimal());
        owner.Dispose();
    }

    [Fact]
    public async Task S5_6_a_size_above_the_limit_is_400_on_the_line_field_with_the_limit_in_the_message()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, width: 130, height: 150)]));
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("120", errors.GetProperty("lines[0].width")[0].GetString());
        Assert.Contains("180", errors.GetProperty("lines[0].height")[0].GetString());
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        owner.Dispose();
    }

    [Fact]
    public async Task S5_7_a_contact_request_has_no_lines_and_needs_a_message()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var ok = await SalesApi.PostAsync(anonymous, SalesApi.Contact());
        var quote = await ok.Content.ReadFromJsonAsync<JsonElement>();
        var noMessage = await SalesApi.PostAsync(anonymous, SalesApi.Contact(notes: " "));
        var noLines = await SalesApi.PostAsync(anonymous, SalesApi.Designer([]));
        var contactWithLine = SalesApi.Contact();
        contactWithLine["lines"] = new[] { SalesApi.Line(plain) };
        var withLine = await SalesApi.PostAsync(anonymous, contactWithLine);
        var tooMany = await SalesApi.PostAsync(anonymous, SalesApi.Designer([.. Enumerable.Range(0, 11).Select(_ => (object)SalesApi.Line(plain))]));

        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.Equal(0m, quote.GetProperty("total").GetDecimal());
        Assert.Equal("contact", quote.GetProperty("source").GetString());
        Assert.Empty(quote.GetProperty("lines").EnumerateArray());
        foreach (var refused in new[] { noMessage, noLines, withLine, tooMany })
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("Quote.LinesForSource", await IdentityApi.CodeAsync(refused));
        }

        owner.Dispose();
    }

    [Fact]
    public async Task S5_8_a_filled_bot_trap_is_204_and_nothing_is_saved_and_no_event_is_written()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();
        await factory.ExecuteAsync("TRUNCATE outbox.messages;");

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain)], website: "http://spam.example"));
        var invalidToo = await SalesApi.PostAsync(anonymous, SalesApi.Contact(notes: null, website: "x"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, invalidToo.StatusCode);
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
        Assert.Equal(2, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'quote'"));
        owner.Dispose();
    }

    [Fact]
    public async Task S5_9_the_eleventh_request_in_a_minute_is_429_with_retry_after_and_an_arabic_problem()
    {
        await using var limited = factory.CreateHost(configure: builder =>
        {
            builder.UseSetting("RateLimiting:PublicWrite:Tokens", "10");
            builder.UseSetting("RateLimiting:PublicWrite:PerMinute", "10");
        });
        using var anonymous = factory.CreateBareClient(limited);

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await SalesApi.PostAsync(anonymous, SalesApi.Contact())).StatusCode);
        }

        var eleventh = await SalesApi.PostAsync(anonymous, SalesApi.Contact());

        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
        Assert.True(eleventh.Headers.Contains("Retry-After"));
        Assert.Equal("RateLimit.Exceeded", await IdentityApi.CodeAsync(eleventh));
        Assert.Equal("application/problem+json", eleventh.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task S5_10_two_concurrent_requests_get_two_consecutive_numbers()
    {
        var (owner, _, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var responses = await Task.WhenAll(SalesApi.PostAsync(anonymous, SalesApi.Contact()), SalesApi.PostAsync(anonymous, SalesApi.Contact()));
        var numbers = new List<string>();
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            numbers.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("no").GetString()!);
        }

        Assert.Equal(["Q-0003", "Q-0004"], numbers.Order());
        owner.Dispose();
    }

    [Fact]
    public async Task S5_11_a_quotes_viewer_gets_the_created_event_and_a_user_without_the_permission_does_not()
    {
        var viewerId = Guid.CreateVersion7();
        var otherId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "quotes.view");
        factory.Permissions.Grant(otherId, "customers.view");
        using var viewer = factory.ClientFor(viewerId);
        using var other = factory.ClientFor(otherId);
        using var anonymous = factory.CreateBareClient();
        await using var viewerStream = await SseClient.ConnectAsync(viewer);
        await using var otherStream = await SseClient.ConnectAsync(other);

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Contact());
        var quote = await response.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();
        var change = await viewerStream.NextOfTypeAsync("change");

        Assert.Equal("quotes", change.Json.GetProperty("topic").GetString());
        Assert.Equal("created", change.Json.GetProperty("action").GetString());
        Assert.Equal(quote.GetProperty("id").GetString(), change.Json.GetProperty("id").GetString());

        // Part 27 addendum: the "request received" message is a `messages` change, which customers.view may see; the quote itself stays hidden.
        var otherTopics = new List<string>();
        try
        {
            while (true)
            {
                otherTopics.Add((await otherStream.NextOfTypeAsync("change", TimeSpan.FromMilliseconds(800))).Json.GetProperty("topic").GetString()!);
            }
        }
        catch (TimeoutException)
        {
        }

        Assert.DoesNotContain("quotes", otherTopics);
    }

    [Fact]
    public async Task A_new_request_writes_audit_without_a_user_an_activity_line_and_shows_at_once_in_the_cached_list()
    {
        var (owner, _, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();
        _ = await SalesApi.QuotesAsync(owner);
        _ = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");

        var response = await SalesApi.PostAsync(anonymous, SalesApi.Contact());
        var no = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("no").GetString()!;
        var list = await SalesApi.QuotesAsync(owner);
        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE entity = 'sales.quotes' AND action = 'quote.insert' AND actor_id IS NULL"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'quote' AND ref = '{no}' AND topic = 'quotes' AND actor_id IS NULL AND text LIKE '%{no}%'"));
        Assert.Equal(3, list.GetProperty("total").GetInt32());
        Assert.Equal(3, counts.GetProperty("new").GetInt32() + counts.GetProperty("contacted").GetInt32());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM sales.quotes WHERE no = '{no}' AND created_by IS NULL"));
        owner.Dispose();
    }

    [Fact]
    public async Task Product_and_colour_rules_a_missing_or_inactive_product_and_a_colour_the_product_does_not_have_are_422()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();

        var missing = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(Guid.NewGuid())]));
        var colour = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, "black")]));
        await factory.ExecuteAsync("UPDATE catalog.products SET active = false WHERE slug = 'wpc-plain-door'");
        try
        {
            var inactive = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain)]));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
            Assert.Equal("Quote.ProductUnavailable", await IdentityApi.CodeAsync(inactive));
        }
        finally
        {
            await factory.ExecuteAsync("UPDATE catalog.products SET active = true WHERE slug = 'wpc-plain-door'");
        }

        Assert.Equal("Quote.ProductUnavailable", await IdentityApi.CodeAsync(missing));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, colour.StatusCode);
        Assert.Equal("Quote.ColorNotOffered", await IdentityApi.CodeAsync(colour));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        owner.Dispose();
    }

    [Fact]
    public async Task Field_rules_name_phone_email_quantity_and_the_eta_range_are_400_per_field()
    {
        var (owner, plain, _) = await SetupAsync();
        using var anonymous = factory.CreateBareClient();
        var yesterday = DateTime.UtcNow.AddHours(3).AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var farAway = DateTime.UtcNow.AddHours(3).AddDays(400).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var today = IdentityApi.KuwaitToday();

        var bad = SalesApi.Designer([SalesApi.Line(plain, qty: 501)], name: " ", phone: "1234567");
        bad["email"] = "x@y";
        var response = await SalesApi.PostAsync(anonymous, bad);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        var past = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain)], eta: yesterday));
        var far = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain)], eta: farAway));
        var good = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain)], eta: today));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(errors.TryGetProperty("customerName", out _));
        Assert.Contains("8 أرقام", errors.GetProperty("phone")[0].GetString());
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("lines[0].qty", out _));
        Assert.True((await past.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("eta", out _));
        Assert.Equal(HttpStatusCode.BadRequest, far.StatusCode);
        Assert.Equal(HttpStatusCode.Created, good.StatusCode);
        Assert.Equal(today, (await good.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("eta").GetString());
        owner.Dispose();
    }

    [Fact]
    public async Task A_body_above_32_kb_is_413_and_a_bad_source_is_400()
    {
        using var anonymous = factory.CreateBareClient();
        var big = SalesApi.Contact(notes: new string('x', 40 * 1024));
        var badSource = SalesApi.Contact();
        badSource["source"] = "fax";

        var tooBig = await SalesApi.PostAsync(anonymous, big);
        var response = await SalesApi.PostAsync(anonymous, badSource);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooBig.StatusCode);
        Assert.Equal("Request.TooLarge", await IdentityApi.CodeAsync(tooBig));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
