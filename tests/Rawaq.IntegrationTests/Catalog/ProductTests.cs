using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>S03.4 to S03.9 and S03.18: creating, editing, slugs, references, protected deleting and the admin list.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProductTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S03_4_a_bad_size_or_price_is_400_no_colours_is_400_and_an_unknown_colour_is_422()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var narrow = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(width: 55));
        var tall = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(height: 270));
        var free = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(price: 0m));
        var noColours = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(colors: []));
        var repeated = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(colors: ["white", "white"]));
        var unknown = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(colors: ["white", "ultraviolet"]));
        var unknownType = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(type: "plain"));

        Assert.Equal(HttpStatusCode.BadRequest, narrow.StatusCode);
        Assert.Equal("Product.SizeInvalid", await IdentityApi.CodeAsync(narrow));
        Assert.Equal("Product.SizeInvalid", await IdentityApi.CodeAsync(tall));
        Assert.Equal("Product.PriceInvalid", await IdentityApi.CodeAsync(free));
        Assert.Equal(HttpStatusCode.BadRequest, noColours.StatusCode);
        Assert.Equal("Product.ColorsRequired", await IdentityApi.CodeAsync(noColours));
        Assert.Equal("Product.ColorsRequired", await IdentityApi.CodeAsync(repeated));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Product.UnknownColor", await IdentityApi.CodeAsync(unknown));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownType.StatusCode);
        Assert.Equal("Product.UnknownReference", await IdentityApi.CodeAsync(unknownType));
        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM catalog.products"));
    }

    [Fact]
    public async Task A_valid_product_is_created_with_its_colours_in_order_and_a_made_slug()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct("Smart Door", "WPVC", "modern", ["black", "white", "oak"]));
        var product = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/products/{product.GetProperty("id").GetGuid()}", response.Headers.Location!.ToString());
        Assert.Equal(product.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture), response.Headers.ETag!.Tag.Trim('"'));
        Assert.Equal("smart-door", product.GetProperty("slug").GetString());
        Assert.Equal(["black", "white", "oak"], product.GetProperty("colors").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'catalog.products' AND action = 'product.insert'"));

        var detail = await owner.GetAsync($"/api/v1/products/{product.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(response.Headers.ETag, detail.Headers.ETag);
        Assert.Equal(["black", "white", "oak"], (await detail.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("colors").EnumerateArray().Select(c => c.GetString()));
    }

    [Fact]
    public async Task S03_5_a_product_with_a_deactivated_family_is_422_but_an_existing_product_of_that_family_can_still_change_its_price()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = await MasterDataApi.LookupAsync(owner, "door-family", "plain");
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        Assert.Equal(HttpStatusCode.OK, (await MasterDataApi.UpdateLookupAsync(owner, plain, ("active", false))).StatusCode);

        var created = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct("Another Plain", family: "plain"));
        var priced = await CatalogApi.UpdateProductAsync(owner, product, ("price", 39.5m));
        var moved = await CatalogApi.UpdateProductAsync(owner, await CatalogApi.ProductAsync(owner, "pvc-engraved-door"), ("family", "plain"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, created.StatusCode);
        Assert.Equal("Product.InactiveReference", await IdentityApi.CodeAsync(created));
        Assert.Equal(HttpStatusCode.OK, priced.StatusCode);
        Assert.Equal(39.5m, (await priced.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("price").GetDecimal());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, moved.StatusCode);
        Assert.Equal("Product.InactiveReference", await IdentityApi.CodeAsync(moved));
    }

    [Fact]
    public async Task S03_5_a_new_deactivated_colour_is_refused_on_edit_while_an_old_one_is_kept()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        await MasterDataApi.UpdateLookupAsync(owner, await MasterDataApi.LookupAsync(owner, "door-color", "white"), ("active", false));
        await MasterDataApi.UpdateLookupAsync(owner, await MasterDataApi.LookupAsync(owner, "door-color", "black"), ("active", false));

        var keep = await CatalogApi.UpdateProductAsync(owner, product, ("price", 40m));
        var add = await CatalogApi.UpdateProductAsync(owner, await CatalogApi.ProductAsync(owner, "pvc-plain-door"), ("colors", new[] { "white", "lightgrey", "beige", "black" }));

        Assert.Equal(HttpStatusCode.OK, keep.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, add.StatusCode);
        Assert.Equal("Product.InactiveReference", await IdentityApi.CodeAsync(add));
    }

    [Fact]
    public async Task S03_6_a_taken_slug_is_409_and_a_missing_slug_with_a_repeated_english_name_gets_a_numeric_suffix()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var taken = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct("Other", slug: "pvc-plain-door"));
        var second = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct("PVC Plain Door"));
        var third = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct("PVC Plain Door"));
        var bad = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct("Bad", slug: "Not A Slug"));

        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("Product.SlugTaken", await IdentityApi.CodeAsync(taken));
        Assert.Equal("pvc-plain-door-2", (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString());
        Assert.Equal("pvc-plain-door-3", (await third.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString());
        Assert.Equal("Product.SlugInvalid", await IdentityApi.CodeAsync(bad));
    }

    [Fact]
    public async Task An_update_keeps_the_slug_when_none_is_sent_changes_it_when_free_and_refuses_one_that_is_taken()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");

        var kept = await CatalogApi.UpdateProductAsync(owner, product, ("slug", null), ("nameEn", "Renamed Door"));
        var clash = await CatalogApi.UpdateProductAsync(owner, await CatalogApi.ProductAsync(owner, "pvc-plain-door"), ("slug", "pvc-modern-door"));
        var moved = await CatalogApi.UpdateProductAsync(owner, await CatalogApi.ProductAsync(owner, "pvc-plain-door"), ("slug", "plain-door"));

        Assert.Equal("pvc-plain-door", (await kept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString());
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal("Product.SlugTaken", await IdentityApi.CodeAsync(clash));
        Assert.Equal("plain-door", (await moved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString());
        using var anonymous = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/plain-door")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/pvc-plain-door")).StatusCode);
    }

    [Fact]
    public async Task S03_7_deleting_a_product_with_a_bom_and_a_cost_profile_removes_all_three_in_one_transaction_with_audit_and_events()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.ExecuteAsync("DELETE FROM inventory.vouchers; DELETE FROM operations.jobs; DELETE FROM operations.inspections; DELETE FROM sales.orders"); // the seeded orders use the products (and the vouchers the orders), so the delete would be refused
        var product = await CatalogApi.ProductAsync(owner, "wpc-luxury-door");
        var id = CatalogApi.IdOf(product);

        var a = await StockApi.AddItemAsync(owner, "A", 2m);
        var bomEtag = await CatalogApi.BomEtagAsync(owner, id);
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.PutBomAsync(owner, id, CatalogApi.Bom(null, (a, 1m, 0m)), bomEtag)).StatusCode);
        await factory.ExecuteAsync("TRUNCATE public.audit_log, outbox.messages;");

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{id}", CatalogApi.Etag(await CatalogApi.ProductAsync(owner, "wpc-luxury-door")));

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        foreach (var table in new[] { "catalog.products WHERE id", "catalog.cost_profiles WHERE product_id", "catalog.boms WHERE product_id", "catalog.product_colors WHERE product_id", "catalog.bom_lines WHERE product_id" })
        {
            Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM {table} = '{id}'"));
        }

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'catalog.products' AND action = 'product.delete'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'catalog.cost_profiles' AND action = 'cost-profile.delete'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'catalog.boms' AND action = 'bom.delete'"));
        foreach (var topic in new[] { "products", "cost-profiles", "boms" })
        {
            Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM outbox.messages WHERE payload->>'topic' = '{topic}' AND payload->>'action' = 'deleted' AND payload->>'id' = '{id}'"));
        }

        Assert.Equal(9, (await CatalogApi.ProductsAsync(owner)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S03_8_a_product_the_orders_use_cannot_be_deleted_and_deactivating_it_works()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var slug = await factory.ScalarAsync("SELECT p.slug FROM catalog.products p JOIN sales.order_items i ON i.product_id = p.id GROUP BY p.slug ORDER BY count(DISTINCT i.order_id) DESC, p.slug LIMIT 1");
        var orders = (int)await factory.CountAsync($"SELECT count(DISTINCT i.order_id) FROM sales.order_items i JOIN catalog.products p ON p.id = i.product_id WHERE p.slug = '{slug}'");
        var product = await CatalogApi.ProductAsync(owner, slug);

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{CatalogApi.IdOf(product)}", CatalogApi.Etag(product));
        var problem = await IdentityApi.JsonAsync(delete);
        var deactivate = await CatalogApi.UpdateProductAsync(owner, product, ("active", false));

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Product.InUse", problem.GetProperty("code").GetString());
        var usage = Assert.Single(problem.GetProperty("usage").EnumerateArray());
        Assert.Equal("orders", usage.GetProperty("source").GetString());
        Assert.Equal(orders, usage.GetProperty("n").GetInt32());
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.products WHERE slug = '{slug}'"));
    }

    [Fact]
    public async Task S03_9_a_colour_used_by_a_product_cannot_be_deleted_and_the_usage_names_the_products()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var made = await MasterDataApi.CreateLookupAsync(owner, "door-color", "تركواز", new { hex = "#008080" }, "Teal");
        var teal = await made.Content.ReadFromJsonAsync<JsonElement>();
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        await CatalogApi.UpdateProductAsync(owner, product, ("colors", new[] { "white", "teal" }));

        var delete = await MasterDataApi.DeleteLookupAsync(owner, teal);
        var problem = await IdentityApi.JsonAsync(delete);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Lookup.InUse", problem.GetProperty("code").GetString());
        var usage = Assert.Single(problem.GetProperty("usage").EnumerateArray());
        Assert.Equal("products", usage.GetProperty("source").GetString());
        Assert.Equal(1, usage.GetProperty("n").GetInt32());
    }

    [Fact]
    public async Task S03_9_a_door_type_and_a_door_family_with_products_cannot_be_deleted_either()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var pvc = await MasterDataApi.LookupAsync(owner, "door-type", "PVC");
        var luxury = await MasterDataApi.LookupAsync(owner, "door-family", "luxury");

        var type = await MasterDataApi.DeleteLookupAsync(owner, pvc);
        var family = await MasterDataApi.DeleteLookupAsync(owner, luxury);
        var typeUsage = (await IdentityApi.JsonAsync(type)).GetProperty("usage").EnumerateArray().ToDictionary(u => u.GetProperty("source").GetString()!, u => u.GetProperty("n").GetInt32());
        var familyUsage = (await IdentityApi.JsonAsync(family)).GetProperty("usage").EnumerateArray().ToDictionary(u => u.GetProperty("source").GetString()!, u => u.GetProperty("n").GetInt32());

        Assert.Equal(3, typeUsage["products"]);
        Assert.Equal(1, familyUsage["products"]);
        Assert.Equal(HttpStatusCode.Conflict, type.StatusCode);
    }

    [Fact]
    public async Task S03_18_an_update_with_an_old_etag_is_412_and_adding_a_colour_changes_the_version()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        var url = $"/api/v1/products/{CatalogApi.IdOf(product)}";
        var before = await IdentityApi.EtagAsync(owner, url);

        var added = await CatalogApi.UpdateProductAsync(owner, product, ("colors", new[] { "white", "lightgrey", "beige", "oak" }));
        var stale = await CatalogApi.UpdateProductAsync(owner, product, ("price", 99m));
        var staleDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, before);
        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, null, CatalogApi.BodyOf(product));
        var malformed = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, "abc", CatalogApi.BodyOf(product));

        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.NotEqual(before, added.Headers.ETag!.ToString());
        Assert.Equal(added.Headers.ETag, new System.Net.Http.Headers.EntityTagHeaderValue((await owner.GetAsync(url)).Headers.ETag!.Tag));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Concurrency.Stale", await IdentityApi.CodeAsync(stale));
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleDelete.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM catalog.products WHERE slug = 'pvc-plain-door' AND price = 38"));
    }

    [Fact]
    public async Task Removing_a_colour_from_a_product_deletes_its_row_and_reordering_is_kept()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");

        var response = await CatalogApi.UpdateProductAsync(owner, product, ("colors", new[] { "beige", "white" }));

        Assert.Equal(["beige", "white"], (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("colors").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM catalog.product_colors WHERE product_id = '{CatalogApi.IdOf(product)}'"));
    }

    [Fact]
    public async Task The_admin_list_pages_filters_sorts_and_searches_and_shows_hasBom_and_hasCostProfile()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var extra = await CatalogApi.CreateProductAsync(owner, "Zeta Door");
        await factory.ExecuteAsync($"DELETE FROM catalog.boms WHERE product_id = '{extra.GetProperty("id").GetGuid()}'");

        var first = await CatalogApi.ProductsAsync(owner, "page=1&pageSize=4&sort=price");
        var priceDesc = await CatalogApi.ProductsAsync(owner, "sort=-price&pageSize=3");
        var wpcModern = await CatalogApi.ProductsAsync(owner, "type=WPVC&family=modern");
        var search = await CatalogApi.ProductsAsync(owner, "q=LUXURY");
        var arabic = await CatalogApi.ProductsAsync(owner, "q=" + Uri.EscapeDataString("زجاج"));
        var bad = await owner.GetAsync("/api/v1/products?sort=color");

        Assert.Equal(11, first.GetProperty("total").GetInt32());
        Assert.Equal(4, first.GetProperty("items").GetArrayLength());
        Assert.Equal(1, first.GetProperty("page").GetInt32());
        Assert.Equal(4, first.GetProperty("pageSize").GetInt32());
        Assert.Equal([38m, 46m, 50m, 52m], first.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("price").GetDecimal()));
        Assert.Equal([168m, 125m, 112m], priceDesc.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("price").GetDecimal()));
        Assert.Equal("wpc-modern-door", Assert.Single(wpcModern.GetProperty("items").EnumerateArray()).GetProperty("slug").GetString());
        Assert.Equal("wpc-luxury-door", Assert.Single(search.GetProperty("items").EnumerateArray()).GetProperty("slug").GetString());
        Assert.Equal("wpc-glass-door", Assert.Single(arabic.GetProperty("items").EnumerateArray()).GetProperty("slug").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var zeta = (await CatalogApi.ProductsAsync(owner)).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("slug").GetString() == "zeta-door");
        var plain = (await CatalogApi.ProductsAsync(owner)).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("slug").GetString() == "pvc-plain-door");
        Assert.False(zeta.GetProperty("hasBom").GetBoolean());
        Assert.False(zeta.GetProperty("hasCostProfile").GetBoolean());
        Assert.True(plain.GetProperty("hasBom").GetBoolean());
        Assert.True(plain.GetProperty("hasCostProfile").GetBoolean());
        Assert.Equal(["white", "lightgrey", "beige"], plain.GetProperty("colors").EnumerateArray().Select(c => c.GetString()));
    }

    [Fact]
    public async Task Only_the_catalog_permissions_can_write_products_but_any_signed_in_user_can_read_them()
    {
        using var sales = await factory.SignedInClientAsync("noura@rawaq.example");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.ProductAsync(owner, "pvc-plain-door");
        var url = $"/api/v1/products/{CatalogApi.IdOf(product)}";

        var post = await sales.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct());
        var put = await CatalogApi.UpdateProductAsync(sales, product, ("price", 1m));
        var delete = await IdentityApi.SendAsync(sales, HttpMethod.Delete, url, CatalogApi.Etag(product));
        var list = await sales.GetAsync("/api/v1/products");
        var detail = await sales.GetAsync(url);
        var anonymous = await factory.CreateBareClient().GetAsync("/api/v1/products");
        var missing = await owner.GetAsync($"/api/v1/products/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("Product.NotFound", await IdentityApi.CodeAsync(missing));
    }
}
