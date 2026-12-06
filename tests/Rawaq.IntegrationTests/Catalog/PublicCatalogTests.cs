using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>S03.1 to S03.3: the anonymous catalog, its ETag and 304, a change visible on another instance and the live change event.</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicCatalogTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S03_1_the_public_list_has_ten_active_products_with_colours_and_a_deactivated_one_disappears_from_it_and_from_its_details()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await anonymous.GetAsync(CatalogApi.PublicProducts);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("\"h-", response.Headers.ETag!.Tag, StringComparison.Ordinal);
        Assert.Equal("public, max-age=60, stale-while-revalidate=600", response.Headers.CacheControl!.ToString());
        Assert.Equal(10, list.GetArrayLength());
        Assert.All(list.EnumerateArray(), p => Assert.NotEmpty(p.GetProperty("colors").EnumerateArray()));
        var luxury = list.EnumerateArray().Single(p => p.GetProperty("slug").GetString() == "wpc-luxury-door");
        Assert.Equal(["walnut", "oak", "black"], luxury.GetProperty("colors").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(168m, luxury.GetProperty("price").GetDecimal());
        Assert.False(luxury.TryGetProperty("version", out _));
        Assert.False(luxury.TryGetProperty("active", out _));

        var glass = await CatalogApi.ProductAsync(owner, "wpc-glass-door");
        var off = await CatalogApi.UpdateProductAsync(owner, glass, ("active", false));
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);

        Assert.Equal(9, (await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts)).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/wpc-glass-door")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/{CatalogApi.IdOf(glass)}")).StatusCode);
        Assert.Equal(10, (await CatalogApi.ProductsAsync(owner)).GetProperty("total").GetInt32());
        Assert.Equal(9, (await CatalogApi.ProductsAsync(owner, "active=true")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S03_1_the_public_list_is_ordered_by_type_family_and_price_and_filters_by_type_and_family()
    {
        using var anonymous = factory.CreateBareClient();

        var all = await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts);
        var wpc = await anonymous.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}?type=WPVC");
        var plain = await anonymous.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}?family=plain");
        var none = await anonymous.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}?type=PVC&family=luxury");

        var order = all.EnumerateArray().Select(p => (p.GetProperty("type").GetString()!, p.GetProperty("family").GetString()!, p.GetProperty("price").GetDecimal())).ToList();
        Assert.Equal([.. order.OrderBy(o => o.Item1, StringComparer.Ordinal).ThenBy(o => o.Item2, StringComparer.Ordinal).ThenBy(o => o.Item3)], order);
        Assert.Equal(7, wpc.GetArrayLength());
        Assert.Equal(2, plain.GetArrayLength());
        Assert.Equal(0, none.GetArrayLength());
    }

    [Fact]
    public async Task S03_2_the_product_by_slug_and_by_id_is_the_same_and_a_repeat_with_if_none_match_is_304()
    {
        using var anonymous = factory.CreateBareClient();
        var list = await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts);
        var id = list.EnumerateArray().Single(p => p.GetProperty("slug").GetString() == "wpc-luxury-door").GetProperty("id").GetGuid();

        var bySlug = await anonymous.GetAsync($"{CatalogApi.PublicProducts}/wpc-luxury-door");
        var byId = await anonymous.GetAsync($"{CatalogApi.PublicProducts}/{id}");
        var upper = await anonymous.GetAsync($"{CatalogApi.PublicProducts}/WPC-Luxury-Door");

        Assert.Equal(HttpStatusCode.OK, bySlug.StatusCode);
        Assert.Equal(await bySlug.Content.ReadAsStringAsync(), await byId.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, upper.StatusCode);
        Assert.Equal(bySlug.Headers.ETag, byId.Headers.ETag);

        var before = factory.Sql.Count;
        var request = new HttpRequestMessage(HttpMethod.Get, $"{CatalogApi.PublicProducts}/wpc-luxury-door");
        request.Headers.TryAddWithoutValidation("If-None-Match", bySlug.Headers.ETag!.ToString());
        var again = await anonymous.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, again.StatusCode);
        Assert.Equal(before, factory.Sql.Count);

        var listTag = await anonymous.GetAsync(CatalogApi.PublicProducts);
        var listRequest = new HttpRequestMessage(HttpMethod.Get, CatalogApi.PublicProducts);
        listRequest.Headers.TryAddWithoutValidation("If-None-Match", listTag.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.NotModified, (await anonymous.SendAsync(listRequest)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/no-such-door")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task S03_3_a_new_price_is_in_the_next_public_read_on_this_instance_and_on_another_and_a_subscriber_gets_the_event()
    {
        await using var hostB = factory.CreateHost();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");
        using var anonymousA = factory.CreateBareClient();
        using var anonymousB = factory.CreateBareClient(hostB);
        await using var stream = await SseClient.ConnectAsync(viewer);

        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        Assert.Equal(38m, (await anonymousA.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}/pvc-plain-door")).GetProperty("price").GetDecimal());
        Assert.Equal(38m, (await anonymousB.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}/pvc-plain-door")).GetProperty("price").GetDecimal());
        await Task.Delay(300);

        var update = await CatalogApi.UpdateProductAsync(owner, product, ("price", 41.5m));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        await factory.DrainOutboxAsync();

        Assert.Equal(41.5m, (await anonymousA.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}/pvc-plain-door")).GetProperty("price").GetDecimal());
        var watch = System.Diagnostics.Stopwatch.StartNew();
        decimal seenOnB = 0;
        while (watch.Elapsed < TimeSpan.FromSeconds(2))
        {
            seenOnB = (await anonymousB.GetFromJsonAsync<JsonElement>($"{CatalogApi.PublicProducts}/pvc-plain-door")).GetProperty("price").GetDecimal();
            if (seenOnB == 41.5m)
            {
                break;
            }

            await Task.Delay(50);
        }

        Assert.Equal(41.5m, seenOnB);
        Assert.Contains(41.5m, (await anonymousA.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts)).EnumerateArray().Select(p => p.GetProperty("price").GetDecimal()));

        var change = await stream.NextOfTypeAsync("change");
        Assert.Equal("products", change.Json.GetProperty("topic").GetString());
        Assert.Equal(CatalogApi.IdOf(product).ToString(), change.Json.GetProperty("id").GetString());
        Assert.Equal("updated", change.Json.GetProperty("action").GetString());
    }
}
