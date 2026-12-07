using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Catalog;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>S7.23 (the cross-part duties of spec 07 section 1.1) and the BOM list with its lines: the real stock reader, the foreign key, the cache tags and the single-request list.</summary>
[Collection(ApiCollection.Name)]
public sealed class InventoryBomTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S7_23_a_seeded_bom_is_costed_with_the_item_names_an_unknown_item_is_422_and_a_used_item_cannot_be_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));

        var bom = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{productId}");
        var lines = bom.GetProperty("lines").EnumerateArray().ToList();
        var etag = await CatalogApi.BomEtagAsync(owner, productId);
        var ghost = Guid.CreateVersion7();
        var unknown = await CatalogApi.PutBomAsync(owner, productId, CatalogApi.Bom(null, (ghost, 1m, 0m)), etag);
        var problem = await IdentityApi.JsonAsync(unknown);
        var k1 = await StockApi.SeedItemAsync(factory, 1);
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/stock/{k1}", StockApi.Etag(await StockApi.GetItemAsync(owner, k1)));
        var inUse = await IdentityApi.JsonAsync(delete);

        Assert.True(bom.GetProperty("costAvailable").GetBoolean());
        Assert.Equal(10, lines.Count);
        Assert.Equal("بروفايل PVC أبيض", lines[0].GetProperty("itemName").GetString());
        Assert.Equal("متر", lines[0].GetProperty("unit").GetString());
        Assert.Equal(9.87m, lines[0].GetProperty("qtyWithWaste").GetDecimal());
        Assert.Equal(13.818m, lines[0].GetProperty("lineCost").GetDecimal());
        Assert.Equal(27.544m, bom.GetProperty("materialCost").GetDecimal());
        Assert.All(lines, l => Assert.NotEqual(JsonValueKind.Null, l.GetProperty("itemName").ValueKind));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Bom.UnknownStockItem", problem.GetProperty("code").GetString());
        Assert.Equal([ghost.ToString()], problem.GetProperty("itemIds").EnumerateArray().Select(i => i.GetString()));
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("StockItem.InUse", inUse.GetProperty("code").GetString());
        Assert.Contains(inUse.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "bom-lines" && u.GetProperty("n").GetInt32() == 8);
    }

    [Fact]
    public async Task S7_23_changing_the_cost_of_an_item_shows_in_the_cached_bom_and_the_list_and_the_cost_profile()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var k13 = await StockApi.SeedItemAsync(factory, 13); // the carton: one per door, cost 0.55, no waste
        var before = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{productId}");
        var listBefore = await owner.GetFromJsonAsync<JsonElement>("/api/v1/boms?include=lines");
        var profileBefore = (await CatalogApi.CostProfilesAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == productId).GetProperty("bomMaterialCost").GetDecimal();

        var item = await StockApi.GetItemAsync(owner, k13);
        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{k13}", StockApi.Etag(item), StockApi.ItemBody("كرتون تغليف", 1.55m, 200m, "packaging", "قطعة"));
        var after = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{productId}");
        var listAfter = await owner.GetFromJsonAsync<JsonElement>("/api/v1/boms?include=lines");
        var profileAfter = (await CatalogApi.CostProfilesAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == productId).GetProperty("bomMaterialCost").GetDecimal();

        decimal Material(JsonElement list) => list.EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == productId).GetProperty("materialCost").GetDecimal();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(27.544m, before.GetProperty("materialCost").GetDecimal());
        Assert.Equal(28.544m, after.GetProperty("materialCost").GetDecimal());
        Assert.Equal(27.544m, Material(listBefore));
        Assert.Equal(28.544m, Material(listAfter));
        Assert.Equal(1m, profileAfter - profileBefore);
    }

    [Fact]
    public async Task The_bom_list_with_include_lines_gives_every_bom_with_its_lines_and_costs_in_one_request_and_a_handful_of_queries()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["boms"]);

        var before = factory.Sql.Count;
        var response = await owner.GetAsync("/api/v1/boms?include=lines");
        var queries = factory.Sql.Count - before;
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        var headersOnly = await owner.GetFromJsonAsync<JsonElement>("/api/v1/boms");
        var lineCounts = list.EnumerateArray().Select(b => b.GetProperty("lines").GetArrayLength()).ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(10, list.GetArrayLength());
        Assert.InRange(queries, 1, 12); // a few reads whatever the number of BOMs (no query per BOM)
        Assert.Equal(96, lineCounts.Sum());
        Assert.Equal(list.EnumerateArray().Select(b => b.GetProperty("lineCount").GetInt32()), lineCounts);
        foreach (var bom in list.EnumerateArray())
        {
            var productId = bom.GetProperty("productId").GetGuid();
            var single = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{productId}");
            Assert.Equal(single.GetProperty("materialCost").GetDecimal(), bom.GetProperty("materialCost").GetDecimal());
            Assert.Equal(single.GetProperty("lines").GetRawText(), bom.GetProperty("lines").GetRawText());
            Assert.Equal(single.GetProperty("version").GetUInt32(), bom.GetProperty("version").GetUInt32());
        }

        Assert.All(headersOnly.EnumerateArray(), b => Assert.Equal(JsonValueKind.Null, b.GetProperty("lines").ValueKind));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/boms?include=items")).StatusCode);
    }

    [Fact]
    public async Task The_bom_list_costs_come_from_the_sql_join_and_equal_the_colour_weighted_sum_of_the_lines_to_the_millime()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var expected = new Dictionary<Guid, decimal>();
        await using (var connection = new Npgsql.NpgsqlConnection(factory.DatabaseConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand(
                "SELECT l.product_id, round(sum(round(round(l.qty_per_door * (1 + l.waste_pct / 100.0), 4) * i.cost, 3) * CASE WHEN l.color IS NULL THEN 1 ELSE 1.0 / greatest((SELECT count(*) FROM catalog.product_colors c WHERE c.product_id = l.product_id), 1) END), 3) FROM catalog.bom_lines l JOIN inventory.stock_items i ON i.id = l.stock_item_id GROUP BY l.product_id",
                connection);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                expected[reader.GetGuid(0)] = reader.GetDecimal(1);
            }
        }

        var list = await owner.GetFromJsonAsync<JsonElement>("/api/v1/boms");

        Assert.Equal(10, expected.Count);
        foreach (var bom in list.EnumerateArray())
        {
            Assert.Equal(expected[bom.GetProperty("productId").GetGuid()], bom.GetProperty("materialCost").GetDecimal());
        }
    }

    [Fact]
    public async Task A_bom_without_lines_has_a_material_cost_of_zero_in_the_list()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Empty Bom Door");
        var id = product.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom([1, 1, 1, 1]))).StatusCode);

        var list = await owner.GetFromJsonAsync<JsonElement>("/api/v1/boms?include=lines");
        var row = list.EnumerateArray().Single(b => b.GetProperty("productId").GetGuid() == id);

        Assert.Equal(0m, row.GetProperty("materialCost").GetDecimal());
        Assert.Equal(0, row.GetProperty("lines").GetArrayLength());
        Assert.Equal(0, row.GetProperty("lineCount").GetInt32());
    }
}
