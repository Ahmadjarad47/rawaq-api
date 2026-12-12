using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Crm;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S5.13 to S5.17: converting a quote into an order (customer match or creation, prices, due date, double convert, failure and no lines).</summary>
[Collection(ApiCollection.Name)]
public sealed class QuoteConvertTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    private static Task<HttpResponseMessage> Convert(HttpClient client, JsonElement quote, string? etag = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/convert", etag ?? SalesApi.Etag(quote));

    private async Task<JsonElement> NewDesignerQuoteAsync(string phone, string name = "عميل جديد من المصمم", int qty = 3)
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = await SalesApi.ProductIdAsync(owner, "wpc-plain-door");
        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(plain, qty: qty)], name: name, phone: phone));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        return await SalesApi.QuoteByNoAsync(owner, created.GetProperty("no").GetString()!);
    }

    [Fact]
    public async Task S5_13_a_phone_that_matches_a_customer_gives_that_customer_and_an_order_priced_with_the_accessories()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customer = await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("عميلة موجودة", "individual", "9977 1020"));
        await CrmApi.UpdateCustomerAsync(owner, customer, ("status", "inactive"));
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        var detail = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{SalesApi.IdOf(quote)}");

        var customerLines = await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'customer'");
        var response = await Convert(owner, quote);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var order = await OrdersApi.GetAsync(owner, result.GetProperty("orderId").GetGuid());
        var after = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{SalesApi.IdOf(quote)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(result.GetProperty("customerCreated").GetBoolean());
        Assert.Equal(CrmApi.IdOf(customer), result.GetProperty("customerId").GetGuid());
        Assert.Equal("Q-0002", result.GetProperty("quoteNo").GetString());
        Assert.Equal(SalesApi.IdOf(quote), result.GetProperty("quoteId").GetGuid());
        Assert.Equal($"\"{result.GetProperty("quoteVersion").GetUInt32()}\"", response.Headers.ETag!.ToString());
        Assert.Equal("pending", order.GetProperty("status").GetString());
        Assert.Equal(0, order.GetProperty("stage").GetInt32());
        Assert.Equal(result.GetProperty("orderNo").GetString(), order.GetProperty("no").GetString());
        Assert.Equal(CrmApi.IdOf(customer), order.GetProperty("customerId").GetGuid());
        var item = Assert.Single(order.GetProperty("items").EnumerateArray());
        Assert.Equal(107m, item.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(8, item.GetProperty("qty").GetInt32());
        Assert.Equal("oak", item.GetProperty("color").GetString());
        Assert.Equal((100, 220), (item.GetProperty("width").GetInt32(), item.GetProperty("height").GetInt32()));
        Assert.Equal(856m, order.GetProperty("total").GetDecimal());
        Assert.Equal("مشرف", order.GetProperty("site").GetString());
        Assert.Equal("Q-0002", order.GetProperty("quote").GetProperty("no").GetString());
        Assert.StartsWith("Q-0002", order.GetProperty("notes").GetString(), StringComparison.Ordinal);
        Assert.Equal("converted", after.GetProperty("status").GetString());
        Assert.Equal(order.GetProperty("id").GetGuid(), after.GetProperty("order").GetProperty("id").GetGuid());
        Assert.Equal(result.GetProperty("orderNo").GetString(), after.GetProperty("order").GetProperty("no").GetString());
        Assert.Equal(order.GetProperty("id").GetGuid(), after.GetProperty("orderId").GetGuid());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("order").ValueKind);
        Assert.Equal("active", await factory.ScalarAsync($"SELECT status FROM crm.customers WHERE id = '{CrmApi.IdOf(customer)}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'order' AND text LIKE '%{result.GetProperty("orderNo").GetString()}%Q-0002%'"));
        Assert.Equal(customerLines, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'customer'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM sales.quotes WHERE order_id = '{order.GetProperty("id").GetGuid()}'"));
    }

    [Fact]
    public async Task S5_14_a_new_phone_creates_an_individual_customer_and_the_due_date_is_the_eta_or_fourteen_days()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customers = await factory.CountAsync("SELECT count(*) FROM crm.customers");
        var fresh = await NewDesignerQuoteAsync("+965 5000 7788");

        var response = await Convert(owner, fresh);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var order = await OrdersApi.GetAsync(owner, result.GetProperty("orderId").GetGuid());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(result.GetProperty("customerCreated").GetBoolean());
        Assert.Equal(customers + 1, await factory.CountAsync("SELECT count(*) FROM crm.customers"));
        Assert.Equal("individual|active|حولي|عميل جديد من المصمم", await factory.ScalarAsync(
            $"SELECT type || '|' || status || '|' || city || '|' || name FROM crm.customers WHERE id = '{result.GetProperty("customerId").GetGuid()}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.customers WHERE id = '{result.GetProperty("customerId").GetGuid()}' AND notes LIKE 'من عرض Q-%'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'customer'"));
        Assert.Equal("حولي", order.GetProperty("site").GetString());
        Assert.Equal(OrdersApi.DaysFromToday(14), order.GetProperty("dueDate").GetString());

        var withEta = await NewDesignerQuoteAsync("+965 5000 7789");
        await factory.ExecuteAsync($"UPDATE sales.quotes SET eta = current_date + 5 WHERE id = '{SalesApi.IdOf(withEta)}'");
        var past = await NewDesignerQuoteAsync("+965 5000 7790");
        await factory.ExecuteAsync($"UPDATE sales.quotes SET eta = current_date - 3, city = NULL WHERE id = '{SalesApi.IdOf(past)}'");
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["quotes"]);
        withEta = await SalesApi.QuoteByNoAsync(owner, withEta.GetProperty("no").GetString()!);
        past = await SalesApi.QuoteByNoAsync(owner, past.GetProperty("no").GetString()!);

        var etaOrder = await OrdersApi.GetAsync(owner, (await (await Convert(owner, withEta)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetGuid());
        var pastOrder = await OrdersApi.GetAsync(owner, (await (await Convert(owner, past)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetGuid());
        Assert.Equal(OrdersApi.DaysFromToday(5), etaOrder.GetProperty("dueDate").GetString());
        Assert.Equal(OrdersApi.DaysFromToday(14), pastOrder.GetProperty("dueDate").GetString());
        Assert.Equal("—", pastOrder.GetProperty("site").GetString());
    }

    [Fact]
    public async Task S5_15_two_parallel_converts_with_the_same_etag_make_one_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await NewDesignerQuoteAsync("+965 5000 7791");
        var orders = await factory.CountAsync("SELECT count(*) FROM sales.orders");

        var responses = await Task.WhenAll(Convert(owner, quote), Convert(owner, quote));
        var codes = responses.Select(r => r.StatusCode).Order().ToList();
        var again = await Convert(owner, await SalesApi.QuoteByNoAsync(owner, quote.GetProperty("no").GetString()!));

        Assert.Equal(HttpStatusCode.OK, codes[0]);
        Assert.Contains(codes[1], new[] { HttpStatusCode.PreconditionFailed, HttpStatusCode.Conflict });
        Assert.Equal(orders + 1, await factory.CountAsync("SELECT count(*) FROM sales.orders"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Quote.AlreadyConverted", await IdentityApi.CodeAsync(again));
    }

    [Fact]
    public async Task S5_16_a_conversion_that_fails_on_a_missing_product_makes_no_customer_no_order_no_number_and_no_event()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await NewDesignerQuoteAsync("+965 5000 7792");
        await factory.ExecuteAsync($"UPDATE sales.quote_lines SET product_id = gen_random_uuid() WHERE quote_id = '{SalesApi.IdOf(quote)}'");
        await factory.DrainOutboxAsync();
        var customers = await factory.CountAsync("SELECT count(*) FROM crm.customers");
        var orders = await factory.CountAsync("SELECT count(*) FROM sales.orders");
        var counter = await factory.CountAsync($"SELECT value FROM numbering.counters WHERE scope = 'order' AND year = {OrdersApi.Today()[..4]}");
        var events = await factory.CountAsync("SELECT count(*) FROM outbox.messages");
        var lines = await factory.CountAsync("SELECT count(*) FROM crm.activities");

        var response = await Convert(owner, quote);
        await factory.DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Quote.ProductMissing", await IdentityApi.CodeAsync(response));
        Assert.Equal(customers, await factory.CountAsync("SELECT count(*) FROM crm.customers"));
        Assert.Equal(orders, await factory.CountAsync("SELECT count(*) FROM sales.orders"));
        Assert.Equal(counter, await factory.CountAsync($"SELECT value FROM numbering.counters WHERE scope = 'order' AND year = {OrdersApi.Today()[..4]}"));
        Assert.Equal(events, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
        Assert.Equal(lines, await factory.CountAsync("SELECT count(*) FROM crm.activities"));
        Assert.Equal("new", await factory.ScalarAsync($"SELECT status FROM sales.quotes WHERE id = '{SalesApi.IdOf(quote)}'"));
    }

    [Fact]
    public async Task S5_17_a_contact_quote_without_lines_is_422_and_the_other_refusals_and_permissions_hold()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var contact = await SalesApi.QuoteByNoAsync(owner, "Q-0001");
        var designer = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        var editorId = Guid.CreateVersion7();
        factory.Permissions.Grant(editorId, "quotes.edit");
        factory.Permissions.Grant(editorId, "quotes.view");
        using var editor = factory.ClientFor(editorId);
        using var anonymous = factory.CreateBareClient();

        var noLines = await Convert(owner, contact);
        var none = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{SalesApi.IdOf(designer)}/convert", null);
        var stale = await Convert(owner, designer, "\"1\"");
        var unknown = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{Guid.NewGuid()}/convert", "\"1\"");
        var forbidden = await Convert(editor, designer);
        var unauthenticated = await Convert(anonymous, designer);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, noLines.StatusCode);
        Assert.Equal("Quote.NoLines", await IdentityApi.CodeAsync(noLines));
        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE status = 'converted'"));
    }

    [Fact]
    public async Task A_lost_quote_converts_and_deleting_the_order_sends_the_quote_back_to_contacted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        await IdentityApi.SendAsync(owner, HttpMethod.Patch, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/status", SalesApi.Etag(quote), new { status = "lost", lostReason = "price" });
        quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");

        var converted = await Convert(owner, quote);
        var result = await converted.Content.ReadFromJsonAsync<JsonElement>();
        var order = await OrdersApi.GetAsync(owner, result.GetProperty("orderId").GetGuid());
        var deleted = await OrdersApi.DeleteAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order));
        var back = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{SalesApi.IdOf(quote)}");

        Assert.Equal(HttpStatusCode.OK, converted.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal("contacted", back.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, back.GetProperty("order").ValueKind);
        Assert.Equal(JsonValueKind.Null, back.GetProperty("orderId").ValueKind);
    }
}
