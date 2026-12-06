using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>S03.13 to S03.17: BOM validation, costing through the stock reader, the stock check, bom.create, and the parent version.</summary>
[Collection(ApiCollection.Name)]
public sealed class BomTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;


    [Fact]
    public async Task S03_13_the_same_material_twice_is_400_a_zero_quantity_is_400_and_a_waste_of_120_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var item = Guid.CreateVersion7();
        var etag = await CatalogApi.BomEtagAsync(owner, id);

        var duplicate = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (item, 1m, 0m), (item, 2m, 0m)), etag);
        var zero = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (item, 0m, 0m)), etag);
        var waste = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (item, 1m, 120m)), etag);
        var noItem = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (Guid.Empty, 1m, 0m)), etag);
        var minutes = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom([-1, 0, 0, 0]), etag);
        var many = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, [.. Enumerable.Range(0, 101).Select(_ => (Guid.CreateVersion7(), 1m, 0m))]), etag);

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal("Bom.DuplicateItem", await IdentityApi.CodeAsync(duplicate));
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal("Bom.QtyInvalid", await IdentityApi.CodeAsync(zero));
        Assert.Equal(HttpStatusCode.BadRequest, waste.StatusCode);
        Assert.Equal("Bom.WasteInvalid", await IdentityApi.CodeAsync(waste));
        Assert.Equal("Bom.LineItemRequired", await IdentityApi.CodeAsync(noItem));
        Assert.Equal("Bom.MinutesInvalid", await IdentityApi.CodeAsync(minutes));
        Assert.Equal("Bom.TooManyLines", await IdentityApi.CodeAsync(many));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.bom_lines WHERE product_id = '{id}'"));
    }

    [Fact]
    public async Task S03_14_the_material_cost_is_qty_with_waste_times_the_unit_cost_summed_and_the_process_total_is_the_minutes_sum()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        factory.StockReader.Available = true;
        var a = factory.StockReader.Add("بروفايل A", 2.000m, "متر");
        var b = factory.StockReader.Add("مفصلة B", 0.500m, "قطعة");
        var etag = await CatalogApi.BomEtagAsync(owner, id);

        var response = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom([18, 30, 10, 6], (a, 9.4m, 5m), (b, 3m, 0m)), etag);
        var bom = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(21.240m, bom.GetProperty("materialCost").GetDecimal());
        Assert.True(bom.GetProperty("costAvailable").GetBoolean());
        Assert.Equal(64m, bom.GetProperty("processTotal").GetDecimal());
        Assert.Equal(18m, bom.GetProperty("processMinutes").GetProperty("cutting").GetDecimal());
        Assert.False(bom.GetProperty("processMinutes").TryGetProperty("total", out _));

        var lines = bom.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal([1, 2], lines.Select(l => l.GetProperty("lineNo").GetInt32()));
        Assert.Equal("بروفايل A", lines[0].GetProperty("itemName").GetString());
        Assert.Equal("متر", lines[0].GetProperty("unit").GetString());
        Assert.Equal(9.87m, lines[0].GetProperty("qtyWithWaste").GetDecimal());
        Assert.Equal(2m, lines[0].GetProperty("unitCost").GetDecimal());
        Assert.Equal(19.74m, lines[0].GetProperty("lineCost").GetDecimal());
        Assert.Equal(1.5m, lines[1].GetProperty("lineCost").GetDecimal());

        var read = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{id}");
        Assert.Equal(21.240m, read.GetProperty("materialCost").GetDecimal());
        var summary = (await CatalogApi.BomsAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == id);
        Assert.Equal(2, summary.GetProperty("lineCount").GetInt32());
        Assert.Equal(21.240m, summary.GetProperty("materialCost").GetDecimal());
        Assert.Equal(64m, summary.GetProperty("processTotal").GetDecimal());
        Assert.Equal("باب PVC سادة", summary.GetProperty("productName").GetString());
        var cost = (await CatalogApi.CostProfilesAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == id);
        Assert.Equal(21.240m, cost.GetProperty("bomMaterialCost").GetDecimal());
    }

    [Fact]
    public async Task S03_15_with_a_stock_a_missing_material_is_422_and_without_one_the_same_request_is_201_with_no_cost()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Bomless Door");
        var id = product.GetProperty("id").GetGuid();
        var ghost = Guid.CreateVersion7();
        factory.StockReader.Available = true;
        var known = factory.StockReader.Add("Known", 1m);

        var refused = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (known, 1m, 0m), (ghost, 2m, 0m)));
        var problem = await IdentityApi.JsonAsync(refused);
        factory.StockReader.Available = false;
        var accepted = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (ghost, 2m, 0m)));
        var bom = await accepted.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("Bom.UnknownStockItem", problem.GetProperty("code").GetString());
        Assert.Equal([ghost.ToString()], problem.GetProperty("itemIds").EnumerateArray().Select(i => i.GetString()));
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        Assert.False(bom.GetProperty("costAvailable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, bom.GetProperty("materialCost").ValueKind);
        var line = bom.GetProperty("lines")[0];
        Assert.Equal(JsonValueKind.Null, line.GetProperty("itemName").ValueKind);
        Assert.Equal(JsonValueKind.Null, line.GetProperty("lineCost").ValueKind);
        Assert.Equal(2m, line.GetProperty("qtyWithWaste").GetDecimal());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.bom_lines WHERE product_id = '{id}'"));
    }

    [Fact]
    public async Task S03_16_bom_edit_without_bom_create_cannot_create_a_bom_but_can_replace_an_existing_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var withBom = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var without = (await CatalogApi.CreateProductAsync(owner, "Bomless Door")).GetProperty("id").GetGuid();
        var userId = Guid.NewGuid();
        factory.Permissions.Grant(userId, "bom.edit");
        factory.Permissions.Grant(userId, "bom.view");
        using var editor = factory.ClientFor(userId);

        var create = await CatalogApi.PutBomAsync(editor, without, CatalogApi.Bom());
        var etag = await CatalogApi.BomEtagAsync(editor, withBom);
        var edit = await CatalogApi.PutBomAsync(editor, withBom, CatalogApi.Bom([1, 2, 3, 4]), etag);

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(create));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.boms WHERE product_id = '{without}'"));
        Assert.Equal(1m, await factory.CountAsync($"SELECT cutting_min FROM catalog.boms WHERE product_id = '{withBom}'"));
    }

    [Fact]
    public async Task S03_16_the_factory_role_can_create_and_the_unauthorised_roles_are_403()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var factoryUser = await factory.SignedInClientAsync("khaled@rawaq.example");
        using var sales = await factory.SignedInClientAsync("noura@rawaq.example");
        var without = (await CatalogApi.CreateProductAsync(owner, "Bomless Door")).GetProperty("id").GetGuid();
        var withBom = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));

        var denied = await sales.GetAsync("/api/v1/boms");
        var deniedOne = await sales.GetAsync($"/api/v1/boms/{withBom}");
        var deniedPut = await CatalogApi.PutBomAsync(sales, withBom, CatalogApi.Bom(), "\"1\"");
        var created = await CatalogApi.PutBomAsync(factoryUser, without, CatalogApi.Bom());
        var deniedDelete = await IdentityApi.SendAsync(factoryUser, HttpMethod.Delete, $"/api/v1/boms/{without}", created.Headers.ETag!.ToString());

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedOne.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedPut.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"/api/v1/boms/{without}", created.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, deniedDelete.StatusCode);
    }

    [Fact]
    public async Task S03_17_changing_the_lines_moves_the_bom_version_and_evicts_the_cached_reads()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        factory.StockReader.Available = true;
        var a = factory.StockReader.Add("A", 2m);
        var b = factory.StockReader.Add("B", 1m);
        var etag = await CatalogApi.BomEtagAsync(owner, id);
        var versionBefore = (await CatalogApi.BomsAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == id).GetProperty("version").GetUInt32();
        var cachedLines = (await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{id}")).GetProperty("lines").GetArrayLength();
        Assert.Equal(0, cachedLines);

        var first = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (a, 1m, 0m)), etag);
        var versionMid = (await CatalogApi.BomsAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == id).GetProperty("version").GetUInt32();
        var second = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (b, 4m, 0m), (a, 1m, 10m)), first.Headers.ETag!.ToString());
        var versionAfter = (await CatalogApi.BomsAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == id).GetProperty("version").GetUInt32();
        var read = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{id}");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.NotEqual(versionBefore, versionMid);
        Assert.NotEqual(versionMid, versionAfter);
        Assert.Equal(2, read.GetProperty("lines").GetArrayLength());
        Assert.Equal([b, a], read.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("itemId").GetGuid()));
        Assert.Equal(second.Headers.ETag, new System.Net.Http.Headers.EntityTagHeaderValue((await owner.GetAsync($"/api/v1/boms/{id}")).Headers.ETag!.Tag));
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM catalog.bom_lines WHERE product_id = '{id}'"));
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'catalog.boms' AND entity_id = '{id}' AND action = 'bom.update'"));
    }

    [Fact]
    public async Task Replacing_the_same_materials_in_a_different_order_works_even_with_the_unique_item_per_bom_index()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var first = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (a, 1m, 0m), (b, 2m, 0m)), await CatalogApi.BomEtagAsync(owner, id));

        var swapped = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (b, 2m, 0m), (a, 1m, 0m)), first.Headers.ETag!.ToString());
        var bom = await swapped.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, swapped.StatusCode);
        Assert.Equal([b, a], bom.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("itemId").GetGuid()));
        Assert.Equal([1, 2], bom.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("lineNo").GetInt32()));
    }

    [Fact]
    public async Task An_update_needs_the_bom_version_a_stale_one_is_412_and_a_product_without_one_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var etag = await CatalogApi.BomEtagAsync(owner, id);
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom([5, 5, 5, 5]), etag)).StatusCode);

        var missing = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom());
        var stale = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(), etag);
        var ghost = await CatalogApi.PutBomAsync(owner, Guid.NewGuid(), CatalogApi.Bom());
        var none = await owner.GetAsync($"/api/v1/boms/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ghost.StatusCode);
        Assert.Equal("Product.NotFound", await IdentityApi.CodeAsync(ghost));
        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal("Bom.NotFound", await IdentityApi.CodeAsync(none));
    }

    [Fact]
    public async Task A_bom_of_an_inactive_product_is_allowed_and_a_bom_is_deleted_with_its_lines()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var a = Guid.CreateVersion7();
        var saved = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (a, 1m, 0m)), await CatalogApi.BomEtagAsync(owner, id));
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.UpdateProductAsync(owner, product, ("active", false))).StatusCode);

        var stillEdits = await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom([7, 7, 7, 7], (a, 3m, 0m)), saved.Headers.ETag!.ToString());
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/boms/{id}", stillEdits.Headers.ETag!.ToString());

        Assert.Equal(HttpStatusCode.OK, stillEdits.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.bom_lines WHERE product_id = '{id}'"));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/boms/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/boms/{id}", stillEdits.Headers.ETag!.ToString())).StatusCode);
    }

    [Fact]
    public async Task The_bom_list_has_a_row_per_bom_with_the_process_minutes_and_no_cost_without_the_inventory_part()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var boms = await CatalogApi.BomsAsync(owner);

        Assert.Equal(10, boms.GetArrayLength());
        var plain = boms.EnumerateArray().Single(r => r.GetProperty("productName").GetString() == "باب PVC سادة");
        Assert.Equal(18m, plain.GetProperty("processMinutes").GetProperty("cutting").GetDecimal());
        Assert.Equal(64m, plain.GetProperty("processTotal").GetDecimal());
        Assert.Equal(0, plain.GetProperty("lineCount").GetInt32());
        Assert.False(plain.GetProperty("costAvailable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, plain.GetProperty("materialCost").ValueKind);
    }
}
