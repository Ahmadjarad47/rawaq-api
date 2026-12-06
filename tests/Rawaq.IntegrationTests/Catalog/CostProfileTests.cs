using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>S03.10 to S03.12: cost profile upsert, the costs list with margins, and who can see and change costs.</summary>
[Collection(ApiCollection.Name)]
public sealed class CostProfileTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static JsonElement Row(JsonElement rows, Guid productId) =>
        rows.EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == productId);

    [Fact]
    public async Task S03_10_the_first_save_is_201_without_if_match_a_second_without_it_is_428_and_with_the_etag_is_200_with_the_unit_cost()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Costed Door");
        var id = product.GetProperty("id").GetGuid();

        var first = await CatalogApi.PutCostAsync(owner, id, 10m, 5m, 8m);
        var created = await first.Content.ReadFromJsonAsync<JsonElement>();
        var again = await CatalogApi.PutCostAsync(owner, id, 11m, 5m, 8m);
        var second = await CatalogApi.PutCostAsync(owner, id, 12m, 6m, 8m, first.Headers.ETag!.ToString());
        var saved = await second.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal($"/api/v1/cost-profiles/{id}", first.Headers.Location!.ToString());
        Assert.Equal(16.2m, created.GetProperty("unitCost").GetDecimal());
        Assert.Equal(HttpStatusCode.PreconditionRequired, again.StatusCode);
        Assert.Equal("Concurrency.PreconditionRequired", await IdentityApi.CodeAsync(again));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.NotEqual(first.Headers.ETag, second.Headers.ETag);
        Assert.Equal(19.44m, saved.GetProperty("unitCost").GetDecimal());

        var row = Row(await CatalogApi.CostProfilesAsync(owner), id);
        Assert.Equal(19.44m, row.GetProperty("unitCost").GetDecimal());
        Assert.True(row.GetProperty("hasProfile").GetBoolean());
        Assert.Equal(12m, row.GetProperty("materialCost").GetDecimal());
    }

    [Fact]
    public async Task S03_10_a_stale_etag_is_412_and_a_malformed_one_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        var id = CatalogApi.IdOf(plain);
        var url = $"/api/v1/cost-profiles/{id}";
        var etag = await IdentityApi.EtagAsync(owner, url);
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.PutCostAsync(owner, id, 20m, 8m, 8m, etag)).StatusCode);

        var stale = await CatalogApi.PutCostAsync(owner, id, 21m, 8m, 8m, etag);
        var malformed = await CatalogApi.PutCostAsync(owner, id, 21m, 8m, 8m, "not-an-etag");

        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Concurrency.Stale", await IdentityApi.CodeAsync(stale));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
    }

    [Fact]
    public async Task S03_11_the_costs_list_has_a_row_for_every_product_even_without_a_profile_and_flags_a_margin_below_25_percent()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        var modern = await CatalogApi.ProductAsync(owner, "pvc-modern-door");
        await factory.ExecuteAsync($"DELETE FROM catalog.cost_profiles WHERE product_id = '{CatalogApi.IdOf(modern)}'");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/cost-profiles/{CatalogApi.IdOf(plain)}");
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.PutCostAsync(owner, CatalogApi.IdOf(plain), 25m, 5m, 0m, etag)).StatusCode);

        var rows = await CatalogApi.CostProfilesAsync(owner);

        Assert.Equal(10, rows.GetArrayLength());
        var withoutProfile = Row(rows, CatalogApi.IdOf(modern));
        Assert.False(withoutProfile.GetProperty("hasProfile").GetBoolean());
        Assert.Equal(JsonValueKind.Null, withoutProfile.GetProperty("version").ValueKind);
        Assert.Equal(0m, withoutProfile.GetProperty("unitCost").GetDecimal());
        Assert.Equal(52m, withoutProfile.GetProperty("profit").GetDecimal());
        Assert.False(withoutProfile.GetProperty("lowMargin").GetBoolean());

        var low = Row(rows, CatalogApi.IdOf(plain));
        Assert.Equal(30m, low.GetProperty("unitCost").GetDecimal());
        Assert.Equal(8m, low.GetProperty("profit").GetDecimal());
        Assert.Equal(21.05m, low.GetProperty("marginPct").GetDecimal());
        Assert.True(low.GetProperty("lowMargin").GetBoolean());
        Assert.Equal("pvc-plain-door", plain.GetProperty("slug").GetString());
        Assert.Equal("باب PVC سادة", low.GetProperty("name").GetString());
        Assert.Equal("PVC", low.GetProperty("type").GetString());

        var seeded = Row(rows, CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "wpc-luxury-door")));
        Assert.Equal(105.235m, seeded.GetProperty("unitCost").GetDecimal());
        Assert.False(seeded.GetProperty("lowMargin").GetBoolean());
        Assert.Equal(JsonValueKind.Null, seeded.GetProperty("bomMaterialCost").ValueKind);
        Assert.Equal(1, (await CatalogApi.CostProfilesAsync(owner)).EnumerateArray().Count(r => r.GetProperty("lowMargin").GetBoolean()));
    }

    [Fact]
    public async Task S03_11_the_active_filter_works_and_a_cost_profile_of_an_inactive_product_is_allowed()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var glass = await CatalogApi.ProductAsync(owner, "wpc-glass-door");
        await CatalogApi.UpdateProductAsync(owner, glass, ("active", false));

        var active = await owner.GetFromJsonAsync<JsonElement>("/api/v1/cost-profiles?active=true");
        var inactive = await owner.GetFromJsonAsync<JsonElement>("/api/v1/cost-profiles?active=false");
        var saved = await CatalogApi.PutCostAsync(owner, CatalogApi.IdOf(glass), 30m, 10m, 5m, await IdentityApi.EtagAsync(owner, $"/api/v1/cost-profiles/{CatalogApi.IdOf(glass)}"));

        Assert.Equal(9, active.GetArrayLength());
        Assert.Equal(1, inactive.GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    [Fact]
    public async Task S03_12_sales_cannot_see_the_costs_but_can_read_products()
    {
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));

        var costs = await noura.GetAsync("/api/v1/cost-profiles");
        var one = await noura.GetAsync($"/api/v1/cost-profiles/{id}");
        var put = await CatalogApi.PutCostAsync(noura, id, 1m, 1m, 1m, "\"1\"");
        var products = await noura.GetAsync("/api/v1/products");

        Assert.Equal(HttpStatusCode.Forbidden, costs.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, one.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(HttpStatusCode.OK, products.StatusCode);
    }

    [Fact]
    public async Task The_accountant_can_view_and_edit_but_only_accounting_delete_removes_a_profile()
    {
        using var accountant = await factory.SignedInClientAsync("mariam@rawaq.example");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var url = $"/api/v1/cost-profiles/{id}";

        var read = await accountant.GetAsync(url);
        var edit = await CatalogApi.PutCostAsync(accountant, id, 20m, 8m, 8m, read.Headers.ETag!.ToString());
        var deniedDelete = await IdentityApi.SendAsync(accountant, HttpMethod.Delete, url, edit.Headers.ETag!.ToString());
        var staleDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, read.Headers.ETag!.ToString());
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, edit.Headers.ETag!.ToString());
        var gone = await owner.GetAsync(url);
        var again = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, edit.Headers.ETag!.ToString());

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal("CostProfile.NotFound", await IdentityApi.CodeAsync(gone));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task R9_invalid_costs_are_400_with_the_failed_fields_and_an_unknown_product_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Costed Door");
        var id = product.GetProperty("id").GetGuid();

        var bad = await CatalogApi.PutCostAsync(owner, id, -1m, 0m, 600m);
        var problem = await IdentityApi.JsonAsync(bad);
        var ghost = await CatalogApi.PutCostAsync(owner, Guid.NewGuid(), 1m, 1m, 1m);

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("CostProfile.Invalid", problem.GetProperty("code").GetString());
        Assert.Equal(["material", "overhead"], problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(HttpStatusCode.NotFound, ghost.StatusCode);
        Assert.Equal("Product.NotFound", await IdentityApi.CodeAsync(ghost));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.cost_profiles WHERE product_id = '{id}'"));
    }

    [Fact]
    public async Task A_cost_change_evicts_the_cached_list_and_an_edited_price_changes_the_margin()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        var id = CatalogApi.IdOf(plain);
        var before = Row(await CatalogApi.CostProfilesAsync(owner), id);
        Assert.Equal(37.4m, Math.Round(before.GetProperty("marginPct").GetDecimal(), 1));

        await CatalogApi.PutCostAsync(owner, id, 30m, 5m, 0m, $"\"{before.GetProperty("version").GetUInt32()}\"");
        var afterCost = Row(await CatalogApi.CostProfilesAsync(owner), id);
        await CatalogApi.UpdateProductAsync(owner, plain, ("price", 70m));
        var afterPrice = Row(await CatalogApi.CostProfilesAsync(owner), id);

        Assert.Equal(35m, afterCost.GetProperty("unitCost").GetDecimal());
        Assert.Equal(7.89m, afterCost.GetProperty("marginPct").GetDecimal());
        Assert.Equal(70m, afterPrice.GetProperty("price").GetDecimal());
        Assert.Equal(50m, afterPrice.GetProperty("marginPct").GetDecimal());
        Assert.False(afterPrice.GetProperty("lowMargin").GetBoolean());
    }
}
