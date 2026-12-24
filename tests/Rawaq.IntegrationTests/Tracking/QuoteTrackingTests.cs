using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>Part 27 addendum: a quote request from the site is tracked from the moment it is sent (its own page, the lookup by the quote number, the "received" message), and its order keeps the same link.</summary>
[Collection(ApiCollection.Name)]
public sealed class QuoteTrackingTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Phone = "+965 9933 4455";

    public Task InitializeAsync() => TrackingApi.ResetAsync(factory);

    public Task DisposeAsync() => TrackingApi.ResetAsync(factory);

    private async Task<JsonElement> SendQuoteAsync()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = await SalesApi.ProductIdAsync(owner, "wpc-plain-door");
        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, qty: 2)], name: "أحمد المتابع", phone: Phone));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task A_sent_quote_has_a_tracking_page_the_lookup_finds_it_by_the_quote_number_and_the_received_message_is_queued()
    {
        var created = await SendQuoteAsync();
        var no = created.GetProperty("no").GetString()!;
        var token = created.GetProperty("trackingToken").GetString()!;
        Assert.Matches("^[0-9a-f]{32}$", token);
        using var visitor = factory.CreateBareClient();

        var page = await TrackingApi.PublicOkAsync(visitor, token);
        Assert.Equal("quote", page.GetProperty("phase").GetString());
        Assert.Equal(no, page.GetProperty("orderNo").GetString());
        Assert.Equal("أحمد", page.GetProperty("firstName").GetString());
        Assert.Equal("active", page.GetProperty("state").GetString());
        Assert.Equal(-1, page.GetProperty("stage").GetInt32());
        Assert.Equal(8, page.GetProperty("timeline").GetArrayLength());
        Assert.Equal("received", page.GetProperty("timeline")[0].GetProperty("key").GetString());
        Assert.Equal("done", TrackingApi.StepStatus(page, 0));
        Assert.Equal("review", page.GetProperty("timeline")[1].GetProperty("key").GetString());
        Assert.Equal("current", TrackingApi.StepStatus(page, 1));
        Assert.Equal("upcoming", TrackingApi.StepStatus(page, 2));
        Assert.Equal(2, page.GetProperty("doorCount").GetInt32());
        Assert.Single(page.GetProperty("lines").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("payment").ValueKind);

        foreach (var typed in new[] { no, no.ToLowerInvariant(), no.Replace("-", " ", StringComparison.Ordinal) })
        {
            var hit = await TrackingApi.LookupAsync(visitor, typed, "9933 4455");
            Assert.Equal(HttpStatusCode.OK, hit.StatusCode);
            Assert.Equal(token, (await IdentityApi.JsonAsync(hit)).GetProperty("token").GetString());
        }

        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, no, "+965 1111 2222")).StatusCode);

        var quoteId = created.GetProperty("id").GetGuid();
        Assert.Equal(1, await factory.CountAsync(
            $"SELECT count(*) FROM messaging.outbound_messages WHERE subject_type = 'quotes' AND subject_id = '{quoteId}' AND template_code = 'tracking-quote-received' AND body LIKE '%/track/{token}%'"));
    }

    [Fact]
    public async Task A_contact_message_is_not_an_order_no_tracking_key_no_page_no_lookup_and_its_message_has_no_link()
    {
        using var visitor = factory.CreateBareClient();
        var response = await SalesApi.PostAsync(visitor, SalesApi.Contact("هل تعملون يوم السبت؟", Phone));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        var no = created.GetProperty("no").GetString()!;

        Assert.Equal(JsonValueKind.Null, created.GetProperty("trackingToken").ValueKind);
        Assert.Equal("inquiry-received", await factory.ScalarAsync($"SELECT string_agg(template_code, ',') FROM messaging.outbound_messages WHERE subject_id = '{id}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE subject_id = '{id}' AND body NOT LIKE '%http%' AND body NOT LIKE '%{no}%' AND body NOT LIKE '%طلبك%'"));
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, no, Phone)).StatusCode);

        // One sent before this rule still has a key: its page and its lookup are closed too.
        var old = Guid.NewGuid().ToString("N");
        await factory.ExecuteAsync($"UPDATE sales.quotes SET tracking_token = '{old}' WHERE id = '{id}'");
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.PublicAsync(visitor, old)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, no, Phone)).StatusCode);
    }

    [Fact]
    public async Task The_order_made_from_the_quote_keeps_its_link_and_the_quote_number_still_finds_it()
    {
        var created = await SendQuoteAsync();
        var no = created.GetProperty("no").GetString()!;
        var token = created.GetProperty("trackingToken").GetString()!;
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, no);

        var converted = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/convert", SalesApi.Etag(quote));
        Assert.Equal(HttpStatusCode.OK, converted.StatusCode);
        var orderId = (await IdentityApi.JsonAsync(converted)).GetProperty("orderId").GetGuid();
        Assert.Equal(token, await TrackingApi.TokenOfAsync(factory, orderId));

        using var visitor = factory.CreateBareClient();
        var page = await TrackingApi.PublicOkAsync(visitor, token);
        Assert.Equal("order", page.GetProperty("phase").GetString());
        Assert.StartsWith("ORD-", page.GetProperty("orderNo").GetString(), StringComparison.Ordinal);

        var hit = await TrackingApi.LookupAsync(visitor, no, Phone);
        Assert.Equal(HttpStatusCode.OK, hit.StatusCode);
        Assert.Equal(token, (await IdentityApi.JsonAsync(hit)).GetProperty("token").GetString());
    }

    private async Task<(string No, string Token, Guid OrderId)> SendAndConvertAsync(HttpClient owner)
    {
        var created = await SendQuoteAsync();
        var no = created.GetProperty("no").GetString()!;
        var quote = await SalesApi.QuoteByNoAsync(owner, no);
        var converted = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/convert", SalesApi.Etag(quote));
        Assert.Equal(HttpStatusCode.OK, converted.StatusCode);
        return (no, created.GetProperty("trackingToken").GetString()!, (await IdentityApi.JsonAsync(converted)).GetProperty("orderId").GetGuid());
    }

    [Fact]
    public async Task Deleting_the_order_after_its_link_was_regenerated_does_not_bring_the_old_link_back_on_the_quote()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (no, old, orderId) = await SendAndConvertAsync(owner);
        var order = await OrdersApi.GetAsync(owner, orderId);
        Assert.Equal(HttpStatusCode.OK, (await TrackingApi.ActionAsync(owner, orderId, "regenerate", OrdersApi.Etag(order))).StatusCode);
        var fresh = await TrackingApi.TokenOfAsync(factory, orderId);

        order = await OrdersApi.GetAsync(owner, orderId);
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/orders/{orderId}", OrdersApi.Etag(order));
        Assert.True(delete.IsSuccessStatusCode);

        using var visitor = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.PublicAsync(visitor, old)).StatusCode);
        Assert.Equal(fresh, await factory.ScalarAsync($"SELECT tracking_token FROM sales.quotes WHERE no = '{no}'"));
        var hit = await TrackingApi.LookupAsync(visitor, no, Phone);
        Assert.Equal(fresh, (await IdentityApi.JsonAsync(hit)).GetProperty("token").GetString());
    }

    [Fact]
    public async Task The_quote_number_lookup_needs_the_phone_of_the_orders_customer_now_not_the_phone_the_quote_was_sent_with()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (no, _, orderId) = await SendAndConvertAsync(owner);
        await factory.ExecuteAsync(
            $"UPDATE sales.orders SET customer_id = (SELECT c.id FROM crm.customers c WHERE c.id <> (SELECT customer_id FROM sales.orders WHERE id = '{orderId}') AND c.phone_digits NOT LIKE '%99334455' LIMIT 1) WHERE id = '{orderId}'");

        using var visitor = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, no, Phone)).StatusCode);
    }
}
