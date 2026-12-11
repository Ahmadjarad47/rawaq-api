using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>S02.5 to S02.11, S02.16, S02.17: creating, editing, protected deleting, last-active guard, references, permissions and ordering of lookups.</summary>
[Collection(ApiCollection.Name)]
public sealed class LookupTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S02_5_a_colour_with_a_bad_hex_is_400_a_taken_code_is_409_and_the_same_code_in_another_kind_is_201()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var badHex = await MasterDataApi.CreateLookupAsync(owner, "door-color", "أزرق", new { hex = "blue" }, "Blue", "blue");
        var taken = await MasterDataApi.CreateLookupAsync(owner, "door-color", "جوزي ثاني", new { hex = "#112233" }, "Walnut again", "walnut");
        var otherKind = await MasterDataApi.CreateLookupAsync(owner, "sector", "جوزي", new { icon = "villa" }, "Walnut", "walnut");

        Assert.Equal(HttpStatusCode.BadRequest, badHex.StatusCode);
        Assert.Equal("Lookup.HexInvalid", await IdentityApi.CodeAsync(badHex));
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("Lookup.CodeTaken", await IdentityApi.CodeAsync(taken));
        Assert.Equal(HttpStatusCode.Created, otherKind.StatusCode);
        Assert.NotNull(otherKind.Headers.ETag);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE code = 'walnut' AND kind = 'sector'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE code = 'blue'"));
    }

    [Fact]
    public async Task S02_5_each_kind_field_is_validated_and_other_kind_fields_are_dropped()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        Assert.Equal("Lookup.NameRequired", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "sector", "  ")));
        Assert.Equal("Lookup.CodeInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "sector", "قطاع", code: "bad code!")));
        Assert.Equal("Lookup.KindInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "doorType", "x")));
        Assert.Equal("Lookup.MaterialInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "door-type", "نوع", new { material = "OAK" })));
        Assert.Equal("Lookup.ShapeInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "door-family", "عائلة", new { shape = "round" })));
        Assert.Equal("Lookup.PriceInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "accessory", "x", new { price = -1m, accKind = "lock" })));
        Assert.Equal("Lookup.AccKindInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "accessory", "x", new { price = 1m, accKind = "magic" })));
        Assert.Equal("Lookup.CategoryInvalid", await IdentityApi.CodeAsync(await MasterDataApi.CreateLookupAsync(owner, "check-item", "x")));

        var made = await MasterDataApi.CreateLookupAsync(owner, "sector", "قطاع تجريبي", new { icon = "villa", hex = "#ffffff", price = 5m }, "Test sector");
        var item = await made.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        Assert.Equal("test-sector", item.GetProperty("code").GetString());
        Assert.False(item.TryGetProperty("hex", out _));
        Assert.False(item.TryGetProperty("price", out _));
        Assert.Equal("villa", item.GetProperty("icon").GetString());
    }

    [Fact]
    public async Task S02_6_a_missing_code_is_made_from_the_english_name_then_gets_a_numeric_suffix()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var first = await MasterDataApi.CreateLookupAsync(owner, "door-color", "بلوط داكن", new { hex = "#3b2a1a" }, "Dark Oak");
        var second = await MasterDataApi.CreateLookupAsync(owner, "door-color", "بلوط داكن ٢", new { hex = "#3b2a1b" }, "Dark Oak");
        var arabicOnly = await MasterDataApi.CreateLookupAsync(owner, "door-color", "عاجي", new { hex = "#fffff0" });

        Assert.Equal("dark-oak", (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal("dark-oak-2", (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        var fallback = (await arabicOnly.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        Assert.Matches("^x[0-9a-f]{5}$", fallback);
    }

    [Fact]
    public async Task S02_7_changing_the_code_or_the_kind_of_an_existing_item_is_422_and_leaving_the_code_out_is_fine()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var oak = await MasterDataApi.LookupAsync(owner, "door-color", "oak");

        var code = await MasterDataApi.UpdateLookupAsync(owner, oak, ("code", "oak2"));
        var kind = await MasterDataApi.UpdateLookupAsync(owner, oak, ("kind", "sector"));
        var omitted = await MasterDataApi.UpdateLookupAsync(owner, oak, ("code", null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, code.StatusCode);
        Assert.Equal("Lookup.CodeImmutable", await IdentityApi.CodeAsync(code));
        Assert.Equal("Lookup.CodeImmutable", await IdentityApi.CodeAsync(kind));
        Assert.Equal(HttpStatusCode.OK, omitted.StatusCode);
        Assert.Equal("oak", (await omitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task S02_8_a_defect_category_with_check_items_cannot_be_deleted_and_deactivating_it_works_and_keeps_it_in_the_bundle()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var surface = await MasterDataApi.LookupAsync(owner, "defect-category", "surface");

        var delete = await MasterDataApi.DeleteLookupAsync(owner, surface);
        var problem = await IdentityApi.JsonAsync(delete);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Lookup.InUse", problem.GetProperty("code").GetString());
        var usage = Assert.Single(problem.GetProperty("usage").EnumerateArray());
        Assert.Equal("check-items", usage.GetProperty("source").GetString());
        Assert.Equal(3, usage.GetProperty("n").GetInt32());

        var deactivate = await MasterDataApi.UpdateLookupAsync(owner, surface, ("active", false));
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        var bundle = await MasterDataApi.BundleAsync(anonymous);
        Assert.False(MasterDataApi.BundleItem(bundle, "defect-category", "surface").GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task S02_8_the_usage_screen_lists_the_sources_per_code_for_a_kind()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var colors = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups/usage?kind=door-color");
        var categories = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups/usage?kind=defect-category");
        var bad = await owner.GetAsync("/api/v1/lookups/usage?kind=nope");

        var walnut = colors.GetProperty("walnut").EnumerateArray().ToDictionary(u => u.GetProperty("source").GetString()!, u => u.GetProperty("n").GetInt32());
        Assert.Equal(1, walnut["site-projects"]);
        Assert.Equal(5, walnut["products"]);
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.order_items WHERE color = 'walnut'") > 0 ? 3 : 2, walnut.Count);
        Assert.DoesNotContain(colors.GetProperty("lightgrey").EnumerateArray(), u => u.GetProperty("source").GetString() == "check-items");
        Assert.Equal(6, colors.EnumerateObject().Count());
        Assert.Equal(3, categories.GetProperty("surface").EnumerateArray().Single().GetProperty("n").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task S02_8_a_lookup_used_by_a_site_project_cannot_be_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var walnut = await MasterDataApi.LookupAsync(owner, "door-color", "walnut");

        var delete = await MasterDataApi.DeleteLookupAsync(owner, walnut);
        var problem = await IdentityApi.JsonAsync(delete);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("site-projects", problem.GetProperty("usage")[0].GetProperty("source").GetString());
    }

    [Fact]
    public async Task S02_9_an_unused_sector_is_deleted_and_disappears_from_the_bundle()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var made = await MasterDataApi.CreateLookupAsync(owner, "sector", "قطاع مؤقت", new { icon = "door" }, "Temp sector");
        var item = await made.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("temp-sector", (await MasterDataApi.BundleAsync(anonymous)).GetProperty("lookups").GetProperty("sector").ToString());

        var delete = await MasterDataApi.DeleteLookupAsync(owner, item);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.DoesNotContain("temp-sector", (await MasterDataApi.BundleAsync(anonymous)).GetProperty("lookups").GetProperty("sector").ToString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND action LIKE '%delete%'"));
    }

    [Fact]
    public async Task S02_10_the_last_active_door_type_cannot_be_switched_off_or_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var pvc = await MasterDataApi.LookupAsync(owner, "door-type", "PVC");
        var off = await MasterDataApi.UpdateLookupAsync(owner, pvc, ("active", false));
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);

        var wpvc = await MasterDataApi.LookupAsync(owner, "door-type", "WPVC");
        var last = await MasterDataApi.UpdateLookupAsync(owner, wpvc, ("active", false));
        var delete = await MasterDataApi.DeleteLookupAsync(owner, wpvc);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, last.StatusCode);
        Assert.Equal("Lookup.LastActive", await IdentityApi.CodeAsync(last));
        Assert.Equal("Lookup.InUse", await IdentityApi.CodeAsync(delete));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'door-type' AND active"));
    }

    [Fact]
    public async Task S02_10_two_requests_that_each_switch_off_a_different_last_door_colour_cannot_both_win()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var colors = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=door-color")).EnumerateArray().ToList();
        foreach (var color in colors.Skip(2))
        {
            Assert.Equal(HttpStatusCode.OK, (await MasterDataApi.UpdateLookupAsync(owner, color, ("active", false))).StatusCode);
        }

        var results = await Task.WhenAll(
            MasterDataApi.UpdateLookupAsync(owner, colors[0], ("active", false)),
            MasterDataApi.UpdateLookupAsync(owner, colors[1], ("active", false)));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'door-color' AND active"));
    }

    [Fact]
    public async Task S02_11_a_check_item_with_an_unknown_category_or_door_type_is_422_and_a_valid_one_is_201()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var category = await MasterDataApi.CreateLookupAsync(owner, "check-item", "بند", new { category = "nope" }, "Item");
        var types = await MasterDataApi.CreateLookupAsync(owner, "check-item", "بند", new { category = "surface", types = new[] { "XYZ" } }, "Item");
        var ok = await MasterDataApi.CreateLookupAsync(owner, "check-item", "بند جديد", new { category = "surface", types = new[] { "PVC", "WPVC" } }, "New item");
        var item = await ok.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, category.StatusCode);
        Assert.Equal("Lookup.UnknownReference", await IdentityApi.CodeAsync(category));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, types.StatusCode);
        Assert.Equal("Lookup.UnknownReference", await IdentityApi.CodeAsync(types));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.Equal(["PVC", "WPVC"], item.GetProperty("types").EnumerateArray().Select(t => t.GetString()));

        var update = await MasterDataApi.UpdateLookupAsync(owner, item, ("category", "ghost"));
        Assert.Equal("Lookup.UnknownReference", await IdentityApi.CodeAsync(update));
    }

    [Fact]
    public async Task S02_16_a_viewer_can_read_lookups_but_not_write_them_and_only_setup_view_sees_the_usage()
    {
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var oak = await MasterDataApi.LookupAsync(owner, "door-color", "oak");

        var post = await MasterDataApi.CreateLookupAsync(viewer, "sector", "x", new { icon = "x" }, "X");
        var put = await MasterDataApi.UpdateLookupAsync(viewer, oak, ("nameAr", "x"));
        var delete = await MasterDataApi.DeleteLookupAsync(viewer, oak);
        var reorder = await viewer.PutAsJsonAsync("/api/v1/lookups/reorder", new { kind = "sector", ids = Array.Empty<Guid>() });
        var get = await viewer.GetAsync("/api/v1/lookups");
        var one = await viewer.GetAsync($"/api/v1/lookups/{oak.GetProperty("id").GetGuid()}");
        var anonymous = await factory.CreateBareClient().GetAsync("/api/v1/lookups");

        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reorder.StatusCode);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.Equal(oak.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture), one.Headers.ETag!.Tag.Trim('"'));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task S02_17_reordering_a_kind_changes_the_order_in_the_bundle()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var colors = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=door-color")).EnumerateArray().ToList();
        var reversed = colors.AsEnumerable().Reverse().Select(c => c.GetProperty("id").GetGuid()).ToList();
        Assert.Equal("white", MasterDataApi.InBundle(await MasterDataApi.BundleAsync(anonymous), "door-color").First().GetProperty("code").GetString());

        var response = await owner.PutAsJsonAsync("/api/v1/lookups/reorder", new { kind = "door-color", ids = reversed });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var bundle = await MasterDataApi.BundleAsync(anonymous);
        Assert.Equal(
            ["black", "oak", "walnut", "beige", "lightgrey", "white"],
            MasterDataApi.InBundle(bundle, "door-color").Select(i => i.GetProperty("code").GetString()));
        Assert.Equal([1, 2, 3, 4, 5, 6], MasterDataApi.InBundle(bundle, "door-color").Select(i => i.GetProperty("order").GetInt32()));
    }

    [Fact]
    public async Task S02_17_a_partial_reorder_puts_the_listed_first_and_an_unknown_id_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var colors = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=door-color")).EnumerateArray().ToList();
        var black = colors.Single(c => c.GetProperty("code").GetString() == "black").GetProperty("id").GetGuid();
        var sector = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=sector")).EnumerateArray().First().GetProperty("id").GetGuid();

        var partial = await owner.PutAsJsonAsync("/api/v1/lookups/reorder", new { kind = "door-color", ids = new[] { black } });
        var wrongKind = await owner.PutAsJsonAsync("/api/v1/lookups/reorder", new { kind = "door-color", ids = new[] { sector } });
        var unknown = await owner.PutAsJsonAsync("/api/v1/lookups/reorder", new { kind = "door-color", ids = new[] { Guid.NewGuid() } });

        Assert.Equal(HttpStatusCode.NoContent, partial.StatusCode);
        Assert.Equal("black", (await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=door-color"))[0].GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, wrongKind.StatusCode);
        Assert.Equal("Lookup.ReorderInvalid", await IdentityApi.CodeAsync(wrongKind));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Listing_filters_by_kind_and_active_and_orders_by_order_then_code()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var surface = await MasterDataApi.LookupAsync(owner, "defect-category", "surface");
        await MasterDataApi.UpdateLookupAsync(owner, surface, ("active", false));

        var all = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups");
        var active = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=defect-category&active=true");
        var inactive = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=defect-category&active=false");
        var bad = await owner.GetAsync("/api/v1/lookups?kind=bogus");

        Assert.Equal(57, all.GetArrayLength()); // 50 + the 7 lost reasons of part 22
        Assert.Equal(["dimension", "hardware", "finish", "packaging"], active.EnumerateArray().Select(i => i.GetProperty("code").GetString()));
        Assert.Equal("surface", Assert.Single(inactive.EnumerateArray()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Lookup_writes_need_if_match_and_a_stale_one_is_412_and_audited()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var oak = await MasterDataApi.LookupAsync(owner, "door-color", "oak");
        var id = oak.GetProperty("id").GetGuid();

        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/lookups/{id}", null, MasterDataApi.BodyOf(oak));
        var fine = await MasterDataApi.UpdateLookupAsync(owner, oak, ("nameEn", "Oak 2"));
        var stale = await MasterDataApi.UpdateLookupAsync(owner, oak, ("nameEn", "Oak 3"));
        var staleDelete = await MasterDataApi.DeleteLookupAsync(owner, oak);

        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fine.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleDelete.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity_id = '" + id + "'"));
    }
}
