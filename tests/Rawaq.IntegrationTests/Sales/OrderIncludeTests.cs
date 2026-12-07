using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>The order list <c>include=items,payments</c> (spec 06 section 5): the rows equal the single GETs and the number of queries does not grow with the rows.</summary>
[Collection(ApiCollection.Name)]
public sealed class OrderIncludeTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    private Task EvictAsync() => factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["orders", "customers", "products"]);

    private async Task<(JsonElement Page, long Queries)> MeasureAsync(HttpClient client, string query)
    {
        await EvictAsync();
        var before = factory.Sql.Count;
        var response = await client.GetAsync($"{OrdersApi.Orders}?{query}");
        var queries = factory.Sql.Count - before;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(), queries);
    }

    [Fact]
    public async Task Include_items_and_payments_gives_each_row_exactly_the_arrays_of_the_single_get()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var (page, _) = await MeasureAsync(owner, "pageSize=200&include=items,payments");
        var rows = page.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(28, rows.Count);
        var withPayments = 0;
        foreach (var row in rows)
        {
            var single = await OrdersApi.GetAsync(owner, OrdersApi.IdOf(row));
            Assert.Equal(single.GetProperty("items").GetRawText(), row.GetProperty("items").GetRawText());
            Assert.Equal(single.GetProperty("payments").GetRawText(), row.GetProperty("payments").GetRawText());
            withPayments += row.GetProperty("payments").GetArrayLength() > 0 ? 1 : 0;
        }

        Assert.True(withPayments > 0);
    }

    [Fact]
    public async Task Each_include_is_independent_and_without_include_the_arrays_are_null()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var (plain, _) = await MeasureAsync(owner, "pageSize=5");
        var (itemsOnly, _) = await MeasureAsync(owner, "pageSize=5&include=items");
        var (paymentsOnly, _) = await MeasureAsync(owner, "pageSize=5&include=payments");

        Assert.All(plain.GetProperty("items").EnumerateArray(), r =>
        {
            Assert.Equal(JsonValueKind.Null, r.GetProperty("items").ValueKind);
            Assert.Equal(JsonValueKind.Null, r.GetProperty("payments").ValueKind);
        });
        Assert.All(itemsOnly.GetProperty("items").EnumerateArray(), r =>
        {
            Assert.Equal(JsonValueKind.Array, r.GetProperty("items").ValueKind);
            Assert.NotEqual(0, r.GetProperty("items").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, r.GetProperty("payments").ValueKind);
        });
        Assert.All(paymentsOnly.GetProperty("items").EnumerateArray(), r =>
        {
            Assert.Equal(JsonValueKind.Null, r.GetProperty("items").ValueKind);
            Assert.Equal(JsonValueKind.Array, r.GetProperty("payments").ValueKind);
        });
    }

    [Fact]
    public async Task An_unknown_include_is_a_400_on_the_include_field()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.GetAsync($"{OrdersApi.Orders}?include=items,lines");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem.GetProperty("errors").TryGetProperty("include", out _));
    }

    [Fact]
    public async Task The_query_count_stays_constant_as_the_page_and_the_orders_grow()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var (_, small) = await MeasureAsync(owner, "pageSize=3&include=items,payments");
        var (_, large) = await MeasureAsync(owner, "pageSize=28&include=items,payments");
        for (var i = 0; i < 12; i++)
        {
            await OrdersApi.CreateSimpleAsync(owner, products, 100m + i);
        }

        var (grown, afterGrowth) = await MeasureAsync(owner, "pageSize=40&include=items,payments");
        var (_, withoutInclude) = await MeasureAsync(owner, "pageSize=40");

        Assert.Equal(40, grown.GetProperty("items").GetArrayLength());
        Assert.Equal(small, large);
        Assert.Equal(small, afterGrowth);
        Assert.Equal(withoutInclude + 2, afterGrowth); // exactly one extra query per include
    }
}
