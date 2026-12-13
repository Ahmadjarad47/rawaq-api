using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Crm;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Search;

/// <summary>The acceptance scenarios of spec 14 section 8 (the migration and the index plans are in <see cref="SearchMigrationTests"/>).</summary>
[Collection(ApiCollection.Name)]
public sealed class SearchTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SearchApi.ResetAsync(factory);

    public Task DisposeAsync() => SearchApi.ResetAsync(factory);

    [Fact]
    public async Task S14_1_an_exact_order_number_puts_the_orders_first_with_an_exact_hit_and_its_route()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var result = await SearchApi.OkAsync(owner, data.OrderNo);
        var first = result.GetProperty("groups")[0];
        var hit = first.GetProperty("hits")[0];

        Assert.Equal("orders", SearchApi.Text(first, "type"));
        Assert.Equal((data.OrderId, "order", "exact", data.OrderNo), (hit.GetProperty("id").GetGuid(), SearchApi.Text(hit, "type"), SearchApi.Text(hit, "match"), SearchApi.Text(hit, "title")));
        Assert.Equal($"/admin/orders?open={data.OrderId}", SearchApi.Text(hit, "route"));
        Assert.False(string.IsNullOrEmpty(SearchApi.Text(hit, "status")));
        Assert.Contains(SearchApi.CustomerName, SearchApi.Text(hit, "subtitle"), StringComparison.Ordinal);
        // The order's doors start with its number: they come as prefix hits in their own group.
        Assert.Equal("prefix", SearchApi.Text(SearchApi.Hit(result, "door-units", data.DoorUnitId), "match"));
    }

    [Fact]
    public async Task S14_2_the_start_of_a_number_is_a_prefix_and_a_piece_inside_it_is_contains()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var prefix = await SearchApi.OkAsync(owner, data.OrderNo[..^1], "&types=orders&limit=10");
        var tail = await SearchApi.OkAsync(owner, data.OrderNo[^5..], "&types=orders&limit=10");

        Assert.All(SearchApi.Hits(prefix, "orders"), h => Assert.Equal("prefix", SearchApi.Text(h, "match")));
        Assert.Contains(SearchApi.Hits(prefix, "orders"), h => h.GetProperty("id").GetGuid() == data.OrderId);
        Assert.Equal("contains", SearchApi.Text(SearchApi.Hit(tail, "orders", data.OrderId), "match"));
    }

    [Theory]
    [InlineData("احمد الزعابي")]
    [InlineData("أحمد الزعابى")]
    [InlineData("أَحْمَد الزَّعابي")]
    [InlineData("احـــمد الزعابي")]
    public async Task S14_3_the_alef_forms_the_alef_maqsura_the_tashkeel_and_the_tatweel_do_not_matter(string q)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var result = await SearchApi.OkAsync(owner, q);

        Assert.Equal("exact", SearchApi.Text(SearchApi.Hit(result, "customers", data.CustomerId), "match"));
        Assert.Equal("prefix", SearchApi.Text(SearchApi.Hit(result, "orders", data.OrderId), "match"));
    }

    [Fact]
    public async Task S14_4_a_phone_in_any_form_finds_the_customer_and_a_code_is_not_a_phone()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var full = await SearchApi.OkAsync(owner, "+965 6612 3478", "&types=customers");
        var local = await SearchApi.OkAsync(owner, "66123478", "&types=customers");
        var part = await SearchApi.OkAsync(owner, "6612", "&types=customers&limit=10");
        var code = await SearchApi.OkAsync(owner, "ORD-6612", "&types=customers");

        Assert.Equal("exact", SearchApi.Text(SearchApi.Hit(full, "customers", data.CustomerId), "match"));
        Assert.Equal("exact", SearchApi.Text(SearchApi.Hit(local, "customers", data.CustomerId), "match"));
        Assert.Equal("contains", SearchApi.Text(SearchApi.Hit(part, "customers", data.CustomerId), "match"));
        Assert.Empty(SearchApi.Hits(code, "customers"));
    }

    [Fact]
    public async Task S14_5_each_group_needs_its_view_key()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SearchApi.SeedAsync(factory, owner);
        using var stock = AftersalesApi.ClientWith(factory, "stock.view");
        using var orders = AftersalesApi.ClientWith(factory, "orders.view");
        using var nothing = factory.ClientFor(Guid.CreateVersion7());

        var all = await SearchApi.OkAsync(owner, SearchApi.Word);

        Assert.Equal(["stock-items"], SearchApi.Types(await SearchApi.OkAsync(stock, SearchApi.Word)));
        Assert.Equal(["orders", "projects"], SearchApi.Types(await SearchApi.OkAsync(orders, SearchApi.Word)));
        Assert.Empty(SearchApi.Types(await SearchApi.OkAsync(nothing, SearchApi.Word)));
        Assert.Equal(
            ["orders", "quotes", "customers", "surveys", "projects", "service-tickets", "contacts", "stock-items", "purchase-orders"],
            SearchApi.Types(all));
    }

    [Fact]
    public async Task S14_6_a_group_stops_at_the_limit_and_says_there_is_more()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SearchApi.SeedAsync(factory, owner);
        await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("سعاد الزعابي", phone: "+965 6612 0000"));

        var one = await SearchApi.OkAsync(owner, SearchApi.Word, "&types=customers&limit=1");
        var many = await SearchApi.OkAsync(owner, SearchApi.Word, "&types=customers&limit=10");

        Assert.Single(SearchApi.Hits(one, "customers"));
        Assert.True(SearchApi.Group(one, "customers")!.Value.GetProperty("more").GetBoolean());
        Assert.Equal(2, SearchApi.Hits(many, "customers").Count);
        Assert.False(SearchApi.Group(many, "customers")!.Value.GetProperty("more").GetBoolean());
    }

    [Theory]
    [InlineData("a", "", "q")]
    [InlineData("  ب  ", "", "q")]
    [InlineData("الزعابي", "&limit=11", "limit")]
    [InlineData("الزعابي", "&limit=0", "limit")]
    [InlineData("الزعابي", "&types=orders,foo", "types")]
    public async Task S14_7_a_short_text_a_wrong_limit_or_an_unknown_group_is_a_400(string q, string extra, string rule)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await SearchApi.GetAsync(owner, q, extra);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Search.Invalid", SearchApi.Text(problem, "code"));
        Assert.Equal([rule], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task S14_7_a_text_over_100_characters_is_a_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await SearchApi.GetAsync(owner, new string('ب', 101));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task S14_8_without_a_token_it_is_a_401()
    {
        using var visitor = factory.CreateBareClient();

        var response = await SearchApi.GetAsync(visitor, SearchApi.Word);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task S14_9_types_keeps_only_the_groups_named()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SearchApi.SeedAsync(factory, owner);

        var result = await SearchApi.OkAsync(owner, SearchApi.Word, "&types=customers");

        Assert.Equal(["customers"], SearchApi.Types(result));
    }

    [Fact]
    public async Task S14_10_every_group_finds_its_records_by_their_own_fields_with_the_right_route()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var byWord = await SearchApi.OkAsync(owner, SearchApi.Word, "&limit=10");
        var quoteByPhone = await SearchApi.OkAsync(owner, "66991122", "&types=quotes");
        var quoteByNo = await SearchApi.OkAsync(owner, data.QuoteNo, "&types=quotes");
        var surveyByNo = await SearchApi.OkAsync(owner, data.SurveyNo, "&types=surveys");
        var voucherByOrder = await SearchApi.OkAsync(owner, data.OrderNo, "&types=vouchers");
        var product = await SearchApi.OkAsync(owner, "zaabi pivot", "&types=products");
        var stock = await SearchApi.OkAsync(owner, "برغي 500", "&types=stock-items");
        var ticket = await SearchApi.OkAsync(owner, data.TicketNo, "&types=service-tickets");
        var door = await SearchApi.OkAsync(owner, data.DoorCode.ToLowerInvariant(), "&types=door-units");

        Assert.Equal("exact", SearchApi.Text(SearchApi.Hit(quoteByPhone, "quotes", data.QuoteId), "match"));
        Assert.Equal($"/admin/quotes?open={data.QuoteId}", SearchApi.Text(SearchApi.Hit(quoteByNo, "quotes", data.QuoteId), "route"));
        Assert.Equal("new", SearchApi.Text(SearchApi.Hit(byWord, "quotes", data.QuoteId), "status"));
        Assert.Equal($"/admin/surveys/{data.SurveyId}", SearchApi.Text(SearchApi.Hit(surveyByNo, "surveys", data.SurveyId), "route"));
        Assert.Equal("exact", SearchApi.Text(SearchApi.Hit(surveyByNo, "surveys", data.SurveyId), "match"));
        Assert.Equal($"/admin/projects/{data.ProjectId}", SearchApi.Text(SearchApi.Hit(byWord, "projects", data.ProjectId), "route"));
        Assert.Equal($"/admin/contacts?open={data.ContactId}", SearchApi.Text(SearchApi.Hit(byWord, "contacts", data.ContactId), "route"));
        Assert.Equal($"/admin/purchasing?open={data.PurchaseOrderId}", SearchApi.Text(SearchApi.Hit(byWord, "purchase-orders", data.PurchaseOrderId), "route"));
        Assert.Equal($"/admin/stock?open={data.StockItemId}", SearchApi.Text(SearchApi.Hit(byWord, "stock-items", data.StockItemId), "route"));
        Assert.Equal($"/admin/customers?open={data.CustomerId}", SearchApi.Text(SearchApi.Hit(byWord, "customers", data.CustomerId), "route"));
        Assert.Equal($"/admin/vouchers?open={data.VoucherId}", SearchApi.Text(SearchApi.Hit(voucherByOrder, "vouchers", data.VoucherId), "route"));
        var productHit = SearchApi.Hit(product, "products", data.ProductId);
        Assert.Equal((SearchApi.ProductNameEn, $"/admin/catalog?open={data.ProductId}", "prefix"), (SearchApi.Text(productHit, "titleEn"), SearchApi.Text(productHit, "route"), SearchApi.Text(productHit, "match")));
        Assert.Equal("out", SearchApi.Text(SearchApi.Hit(stock, "stock-items", data.StockItemId), "status"));
        var ticketHit = SearchApi.Hit(ticket, "service-tickets", data.TicketId);
        Assert.Equal(("exact", $"/admin/aftersales?ticket={data.TicketId}", "open"), (SearchApi.Text(ticketHit, "match"), SearchApi.Text(ticketHit, "route"), SearchApi.Text(ticketHit, "status")));
        Assert.Contains(data.DoorCode, SearchApi.Text(ticketHit, "subtitle"), StringComparison.Ordinal);
        var doorHit = SearchApi.Hit(door, "door-units", data.DoorUnitId);
        Assert.Equal(("exact", $"/admin/aftersales?door={data.DoorUnitId}", "in-warranty"), (SearchApi.Text(doorHit, "match"), SearchApi.Text(doorHit, "route"), SearchApi.Text(doorHit, "status")));
    }

    [Fact]
    public async Task S14_11_no_hit_carries_an_amount()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var result = await SearchApi.OkAsync(owner, SearchApi.Word, "&limit=10");
        var byOrder = await SearchApi.OkAsync(owner, data.OrderNo, "&limit=10");
        var names = AftersalesApi.PropertyNames(result).Concat(AftersalesApi.PropertyNames(byOrder)).Select(n => n.ToLowerInvariant()).Distinct().ToList();

        Assert.DoesNotContain(names, n => n.Contains("price", StringComparison.Ordinal) || n.Contains("total", StringComparison.Ordinal)
            || n.Contains("cost", StringComparison.Ordinal) || n.Contains("amount", StringComparison.Ordinal) || n.Contains("paid", StringComparison.Ordinal));
    }

    [Fact]
    public async Task S14_12_the_like_wildcards_of_the_text_are_literal()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SearchApi.SeedAsync(factory, owner);

        var literal = await SearchApi.OkAsync(owner, "50%", "&types=stock-items");
        var underscore = await SearchApi.OkAsync(owner, "5_0", "&types=stock-items");
        var plain = await SearchApi.OkAsync(owner, "500", "&types=stock-items");

        Assert.Empty(SearchApi.Types(literal));
        Assert.Empty(SearchApi.Types(underscore));
        Assert.Equal(["stock-items"], SearchApi.Types(plain));
    }

    [Fact]
    public async Task S14_15_the_response_is_not_stored_and_a_group_with_an_exact_hit_comes_first()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var response = await SearchApi.GetAsync(owner, SearchApi.CustomerName);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var types = SearchApi.Types(result);

        Assert.True(response.Headers.CacheControl?.NoStore, response.Headers.CacheControl?.ToString());
        Assert.Equal("customers", types[0]);
        Assert.Equal("exact", SearchApi.Text(SearchApi.Hit(result, "customers", data.CustomerId), "match"));
        Assert.True(types.ToList().IndexOf("orders") > 0);
        Assert.Equal(SearchApi.CustomerName, SearchApi.Text(result, "q"));
    }

    [Fact]
    public async Task S14_16_two_letters_match_the_start_only()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var data = await SearchApi.SeedAsync(factory, owner);

        var start = await SearchApi.OkAsync(owner, "أح", "&types=customers&limit=10");
        var inside = await SearchApi.OkAsync(owner, "زع", "&types=customers&limit=10");

        Assert.Equal("prefix", SearchApi.Text(SearchApi.Hit(start, "customers", data.CustomerId), "match"));
        Assert.DoesNotContain(SearchApi.Hits(inside, "customers"), h => h.GetProperty("id").GetGuid() == data.CustomerId);
    }
}
