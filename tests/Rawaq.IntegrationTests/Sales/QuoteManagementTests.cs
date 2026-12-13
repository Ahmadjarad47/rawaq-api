using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S5.12, S5.18 and the admin reads: list filters, counts, detail, permissions, status changes and deleting.</summary>
[Collection(ApiCollection.Name)]
public sealed class QuoteManagementTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetSalesAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static Task<HttpResponseMessage> Patch(HttpClient client, JsonElement quote, string status, string? etag = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Patch, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/status", etag ?? SalesApi.Etag(quote), new { status, lostReason = status == "lost" ? "price" : null });

    [Fact]
    public async Task S5_12_the_status_moves_along_the_allowed_transitions_only()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0001");

        var contacted = await Patch(owner, quote, "contacted");
        var back = await Patch(owner, await SalesApi.QuoteByNoAsync(owner, "Q-0001"), "new");
        var convert = await Patch(owner, await SalesApi.QuoteByNoAsync(owner, "Q-0001"), "converted");
        var lost = await Patch(owner, await SalesApi.QuoteByNoAsync(owner, "Q-0001"), "lost");
        var reopened = await Patch(owner, await SalesApi.QuoteByNoAsync(owner, "Q-0001"), "contacted");
        var same = await Patch(owner, await SalesApi.QuoteByNoAsync(owner, "Q-0001"), "contacted");

        Assert.Equal(HttpStatusCode.OK, contacted.StatusCode);
        Assert.Equal("contacted", (await contacted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
        Assert.Equal("Quote.InvalidTransition", await IdentityApi.CodeAsync(back));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, convert.StatusCode);
        Assert.Equal("Quote.UseConvert", await IdentityApi.CodeAsync(convert));
        Assert.Equal(HttpStatusCode.OK, lost.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE entity = 'sales.quotes' AND action = 'quote.update'"));
    }

    [Fact]
    public async Task A_status_change_needs_a_current_etag_and_a_same_status_change_leaves_the_version_alone()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");

        var same = await Patch(owner, quote, "contacted");
        var none = await IdentityApi.SendAsync(owner, HttpMethod.Patch, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/status", null, new { status = "lost" });
        var stale = await Patch(owner, quote, "lost", "\"1\"");
        var unknown = await IdentityApi.SendAsync(owner, HttpMethod.Patch, $"/api/v1/quotes/{Guid.NewGuid()}/status", "\"1\"", new { status = "lost" });

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(SalesApi.Etag(quote), same.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task The_detail_has_the_lines_the_accessory_names_the_etag_and_no_order_yet()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");

        var response = await owner.GetAsync($"/api/v1/quotes/{SalesApi.IdOf(quote)}");
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        var line = detail.GetProperty("lines")[0];
        var contact = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{SalesApi.IdOf(await SalesApi.QuoteByNoAsync(owner, "Q-0001"))}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(SalesApi.Etag(quote), response.Headers.ETag!.ToString());
        Assert.Equal("منى عبدالرحمن", detail.GetProperty("customerName").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("order").ValueKind);
        Assert.Equal(856m, detail.GetProperty("total").GetDecimal());
        Assert.Equal(8, detail.GetProperty("doorCount").GetInt32());
        Assert.Equal(89m, line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(18m, line.GetProperty("accessoriesPerDoor").GetDecimal());
        Assert.Equal("oak", line.GetProperty("color").GetString());
        var names = line.GetProperty("accessories").EnumerateArray().Select(a => a.GetProperty("id").GetString() + ":" + a.GetProperty("name").GetString()).Order().ToList();
        Assert.Contains("handle:مقبض ألمنيوم", names);
        Assert.Equal("Aluminium handle", line.GetProperty("accessories").EnumerateArray().Single(a => a.GetProperty("id").GetString() == "handle").GetProperty("nameEn").GetString());
        Assert.Empty(contact.GetProperty("lines").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/quotes/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task The_list_filters_by_status_source_text_and_dates_and_sorts_and_the_counts_match()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var plain = await SalesApi.ProductIdAsync(owner, "wpc-plain-door");
        await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, qty: 3)], name: "عميل ثالث", phone: "+965 5000 1234", eta: IdentityApi.KuwaitToday()));

        var all = await SalesApi.QuotesAsync(owner);
        var newOnes = await SalesApi.QuotesAsync(owner, "status=new");
        var contacted = await SalesApi.QuotesAsync(owner, "status=contacted");
        var contactSource = await SalesApi.QuotesAsync(owner, "source=contact");
        var byNo = await SalesApi.QuotesAsync(owner, "q=q-0002");
        var byName = await SalesApi.QuotesAsync(owner, "q=" + Uri.EscapeDataString("منى"));
        var byPhone = await SalesApi.QuotesAsync(owner, "q=5000");
        var byTotal = await SalesApi.QuotesAsync(owner, "sort=total");
        var byEta = await SalesApi.QuotesAsync(owner, "sort=eta");
        var future = await SalesApi.QuotesAsync(owner, "from=2099-01-01");
        var todayOnly = await SalesApi.QuotesAsync(owner, $"from={IdentityApi.KuwaitToday()}&to={IdentityApi.KuwaitToday()}");
        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");

        Assert.Equal(3, all.GetProperty("total").GetInt32());
        Assert.Equal(["عميل ثالث", "شركة الأفق للمقاولات", "منى عبدالرحمن"], all.GetProperty("items").EnumerateArray().Select(q => q.GetProperty("customerName").GetString()));
        Assert.Equal(2, newOnes.GetProperty("total").GetInt32());
        Assert.Equal("Q-0002", contacted.GetProperty("items")[0].GetProperty("no").GetString());
        Assert.Equal("Q-0001", contactSource.GetProperty("items")[0].GetProperty("no").GetString());
        Assert.Equal("Q-0002", byNo.GetProperty("items")[0].GetProperty("no").GetString());
        Assert.Equal(1, byName.GetProperty("total").GetInt32());
        Assert.Equal("عميل ثالث", byPhone.GetProperty("items")[0].GetProperty("customerName").GetString());
        Assert.Equal("Q-0002", byTotal.GetProperty("items")[0].GetProperty("no").GetString());
        Assert.NotEqual(JsonValueKind.Null, byEta.GetProperty("items")[0].GetProperty("eta").ValueKind);
        Assert.Equal(JsonValueKind.Null, byEta.GetProperty("items")[2].GetProperty("eta").ValueKind);
        Assert.Equal(0, future.GetProperty("total").GetInt32());
        Assert.Equal(1, todayOnly.GetProperty("total").GetInt32());
        Assert.Equal(3, counts.GetProperty("all").GetInt32());
        Assert.Equal(2, counts.GetProperty("new").GetInt32());
        Assert.Equal(1, counts.GetProperty("contacted").GetInt32());
        Assert.Equal(0, counts.GetProperty("converted").GetInt32());
        Assert.Equal(0, counts.GetProperty("lost").GetInt32());
        Assert.Equal(856m + 3 * 82m, counts.GetProperty("openValue").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/quotes?status=done")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/quotes?sort=name")).StatusCode);
    }

    [Fact]
    public async Task Reading_needs_quotes_view_editing_needs_quotes_edit_and_the_anonymous_visitor_cannot_read_anything()
    {
        var readerId = Guid.CreateVersion7();
        var nobodyId = Guid.CreateVersion7();
        factory.Permissions.Grant(readerId, "quotes.view");
        using var reader = factory.ClientFor(readerId);
        using var nobody = factory.ClientFor(nobodyId);
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0001");

        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/v1/quotes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/v1/quotes/counts")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync("/api/v1/quotes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Patch(reader, quote, "lost")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(reader, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(quote)}", SalesApi.Etag(quote))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/quotes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/quotes/{SalesApi.IdOf(quote)}")).StatusCode);
    }

    [Fact]
    public async Task S5_18_a_new_or_lost_quote_is_deleted_with_its_lines_and_a_contacted_or_converted_one_is_409()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var spam = await SalesApi.QuoteByNoAsync(owner, "Q-0001");
        var contacted = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        await SalesApi.InsertBareOrderAsync(factory, Guid.Parse("01900000-0000-7000-8000-00000000b002"));
        await factory.ExecuteAsync("""
            INSERT INTO sales.quotes (id, no, customer_name, phone, source, status, total, door_count, order_id, status_changed_at, created_at)
            VALUES ('01900000-0000-7000-8000-00000000b001', 'Q-0099', 'محوّل', '+965 9999 9999', 'contact', 'converted', 0, 0, '01900000-0000-7000-8000-00000000b002', now(), now());
            """);
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["quotes"]);
        var converted = await SalesApi.QuoteByNoAsync(owner, "Q-0099");

        var refusedConverted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(converted)}", SalesApi.Etag(converted));
        var refusedContacted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(contacted)}", SalesApi.Etag(contacted));
        var lines = await factory.CountAsync("SELECT count(*) FROM sales.quote_lines");
        await Patch(owner, contacted, "lost");
        var lost = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        var deletedLost = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(lost)}", SalesApi.Etag(lost));
        var noMatch = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(spam)}", null);
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(spam)}", SalesApi.Etag(spam));

        Assert.Equal(HttpStatusCode.Conflict, refusedConverted.StatusCode);
        Assert.Equal("Quote.CannotDelete", await IdentityApi.CodeAsync(refusedConverted));
        Assert.Equal(HttpStatusCode.Conflict, refusedContacted.StatusCode);
        Assert.Equal(1, lines);
        Assert.Equal(HttpStatusCode.NoContent, deletedLost.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.quote_lines"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.quote_line_accessories"));
        Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
    }

    [Fact]
    public async Task A_status_change_and_a_delete_give_events_and_drop_the_cache()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "quotes.view");
        using var viewer = factory.ClientFor(viewerId);
        await using var stream = await SseClient.ConnectAsync(viewer);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0001");
        _ = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");

        await Patch(owner, quote, "contacted");
        await factory.DrainOutboxAsync();
        var updated = await stream.NextOfTypeAsync("change");
        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/quotes/counts");
        var lost = await SalesApi.QuoteByNoAsync(owner, "Q-0001");
        await Patch(owner, lost, "lost");
        var again = await SalesApi.QuoteByNoAsync(owner, "Q-0001");
        await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/quotes/{SalesApi.IdOf(again)}", SalesApi.Etag(again));
        await factory.DrainOutboxAsync();
        var lostEvent = await stream.NextOfTypeAsync("change");
        var deletedEvent = await stream.NextOfTypeAsync("change");

        Assert.Equal("updated", updated.Json.GetProperty("action").GetString());
        Assert.Equal(2, counts.GetProperty("contacted").GetInt32());
        Assert.Equal("updated", lostEvent.Json.GetProperty("action").GetString());
        Assert.Equal("deleted", deletedEvent.Json.GetProperty("action").GetString());
    }
}
