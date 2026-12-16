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
}
