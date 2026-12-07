using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Catalog;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.MasterData;
using static Rawaq.IntegrationTests.Insights.InsightsApi;

namespace Rawaq.IntegrationTests.Insights;

/// <summary>Spec 12 S12.1 to S12.8: the planning settings, the stock lead days, BOM line colours and the planning fields of the public ETA snapshot.</summary>
[Collection(ApiCollection.Name)]
public sealed class PlanningTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/public/eta-snapshot";
    private const string PlanningUrl = "/api/v1/settings/planning";

    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => factory.ResetMasterDataAsync();

    private static object Planning(
        decimal efficiencyPct = 90m, int setupMinutesPerOrder = 15, decimal waitHours = 4m, decimal reworkPct = 3m, int deliveryDays = 2,
        int bigOrderDoors = 40, int bigOrderDeliveryDays = 4, int minLeadDays = 1, int defaultSupplierLeadDays = 7) => new
        {
            efficiencyPct, setupMinutesPerOrder, waitHours, reworkPct, deliveryDays, bigOrderDoors, bigOrderDeliveryDays, minLeadDays, defaultSupplierLeadDays,
        };

    private static async Task<string[]> FailedRulesAsync(HttpResponseMessage response) =>
        [.. (await IdentityApi.JsonAsync(response)).GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!)];

    [Fact]
    public async Task S12_1_a_valid_planning_update_is_200_with_a_new_etag_and_shows_in_the_settings_document()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);
        var before = (await MasterDataApi.SettingsAsync(owner)).GetProperty("planning");
        Assert.Equal(100m, before.GetProperty("efficiencyPct").GetDecimal());
        Assert.Equal(5, before.GetProperty("defaultSupplierLeadDays").GetInt32());

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, etag, Planning());
        var saved = await IdentityApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(etag, response.Headers.ETag!.Tag);
        Assert.Equal(response.Headers.ETag!.Tag.Trim('"'), saved.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture));
        var planning = saved.GetProperty("planning");
        Assert.Equal(90m, planning.GetProperty("efficiencyPct").GetDecimal());
        Assert.Equal(15, planning.GetProperty("setupMinutesPerOrder").GetInt32());
        Assert.Equal(4m, planning.GetProperty("waitHours").GetDecimal());
        Assert.Equal(4, planning.GetProperty("bigOrderDeliveryDays").GetInt32());
        Assert.Equal(7, planning.GetProperty("defaultSupplierLeadDays").GetInt32());
        Assert.Equal(90m, (await MasterDataApi.SettingsAsync(owner)).GetProperty("planning").GetProperty("efficiencyPct").GetDecimal());
    }

    [Fact]
    public async Task S12_1_a_missing_if_match_is_428_a_stale_one_is_412_and_a_value_outside_r1_is_400_with_failed_rules()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);

        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, null, Planning());
        var efficiency = await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, etag, Planning(efficiencyPct: 40m));
        var several = await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, etag, Planning(reworkPct: 60m, deliveryDays: 5, bigOrderDeliveryDays: 3, defaultSupplierLeadDays: 400));
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, etag, Planning())).StatusCode);
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, etag, Planning());

        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, efficiency.StatusCode);
        var efficiencyProblem = await IdentityApi.JsonAsync(efficiency);
        Assert.Equal("Settings.PlanningInvalid", efficiencyProblem.GetProperty("code").GetString());
        Assert.Equal(["efficiency"], efficiencyProblem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!));
        Assert.Equal(["rework", "bigOrderDelivery", "supplierLead"], await FailedRulesAsync(several));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [Fact]
    public async Task S12_2_a_user_without_setup_edit_gets_403()
    {
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");
        var etag = await MasterDataApi.SettingsEtagAsync(viewer);

        var response = await IdentityApi.SendAsync(viewer, HttpMethod.Put, PlanningUrl, etag, Planning());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await IdentityApi.SendAsync(factory.CreateBareClient(), HttpMethod.Put, PlanningUrl, etag, Planning())).StatusCode);
    }

    [Fact]
    public async Task S12_3_a_lead_of_400_days_is_400_and_a_lead_of_12_shows_in_the_snapshot_under_its_key()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();

        var tooLong = StockApi.ItemBody("صنف تجريبي طويل");
        tooLong["leadDays"] = 400;
        var refused = await StockApi.CreateItemAsync(owner, tooLong);
        var body = StockApi.ItemBody("صنف تجريبي مورّد");
        body["leadDays"] = 12;
        var created = await StockApi.CreateItemAsync(owner, body);
        var item = await IdentityApi.JsonAsync(created);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(12, item.GetProperty("leadDays").GetInt32());

        // An item outside every BOM is not tracked: put it in a BOM, then its id is the key (R4) and its lead shows up.
        var product = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        await AddToBomAsync(owner, product, item.GetProperty("id").GetGuid());

        var snapshot = await GetAsync(anonymous, Url);
        Assert.Equal(12, snapshot.GetProperty("leadDays").GetProperty(item.GetProperty("id").GetGuid().ToString()).GetInt32());
        Assert.Equal(12, snapshot.GetProperty("leadDays").GetProperty("board_wpc").GetInt32());
    }

    [Fact]
    public async Task S12_3_the_stock_update_changes_the_lead_and_a_400_day_update_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, "صنف للتعديل");
        var item = await StockApi.GetItemAsync(owner, id);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("leadDays").ValueKind);
        var body = StockApi.ItemBody("صنف للتعديل");

        body["leadDays"] = 400;
        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{id}", StockApi.Etag(item), body);
        body["leadDays"] = 9;
        var updated = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{id}", StockApi.Etag(item), body);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(9, (await IdentityApi.JsonAsync(updated)).GetProperty("leadDays").GetInt32());
    }

    [Fact]
    public async Task S12_4_two_lines_of_one_item_with_different_colours_are_200_the_same_colour_is_400_and_a_colour_the_product_lacks_is_422()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Planning Door", ["white", "oak"]);
        var id = CatalogApi.IdOf(product);
        var item = await StockApi.AddItemAsync(owner, "فيلم مقسّم باللون");

        var ok = await CatalogApi.PutBomAsync(owner, id, BomBody((item, "white", true), (item, "oak", false)));
        var etag = await CatalogApi.BomEtagAsync(owner, id);
        var same = await CatalogApi.PutBomAsync(owner, id, BomBody((item, "white", false), (item, "white", false)), etag);
        var noColorTwice = await CatalogApi.PutBomAsync(owner, id, BomBody((item, null, false), (item, null, false)), etag);
        var unknown = await CatalogApi.PutBomAsync(owner, id, BomBody((item, "black", false)), etag);

        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var lines = (await IdentityApi.JsonAsync(ok)).GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(["white", "oak"], lines.Select(l => l.GetProperty("color").GetString()));
        Assert.Equal([true, false], lines.Select(l => l.GetProperty("scalesWithArea").GetBoolean()));
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        Assert.Equal("Bom.DuplicateItem", await IdentityApi.CodeAsync(same));
        Assert.Equal(HttpStatusCode.BadRequest, noColorTwice.StatusCode);
        Assert.Equal((HttpStatusCode)422, unknown.StatusCode);
        var problem = await IdentityApi.JsonAsync(unknown);
        Assert.Equal("Bom.UnknownColor", problem.GetProperty("code").GetString());
        Assert.Equal(["white", "oak"], problem.GetProperty("colors").EnumerateArray().Select(c => c.GetString()));

        var again = await CatalogApi.PutBomAsync(owner, id, BomBody((item, null, false), (item, "oak", true)), etag);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task S12_5_an_item_without_a_material_key_in_the_bom_of_an_active_product_is_keyed_by_its_id_in_stock_and_boms()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var product = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var item = await StockApi.AddItemAsync(owner, "مادة جديدة من الفني", opening: 25m, min: 5m);
        var before = await GetAsync(anonymous, Url);
        Assert.False(before.GetProperty("stock").TryGetProperty(item.ToString(), out _));

        await AddToBomAsync(owner, product, item, qty: 2m, waste: 10m, scales: true);
        var snapshot = await GetAsync(anonymous, Url);

        Assert.Equal(25m, snapshot.GetProperty("stock").GetProperty(item.ToString()).GetDecimal());
        Assert.Equal(5m, snapshot.GetProperty("minStock").GetProperty(item.ToString()).GetDecimal());
        var line = snapshot.GetProperty("boms").GetProperty(product.ToString()).GetProperty("lines").EnumerateArray()
            .Single(l => l.GetProperty("key").GetString() == item.ToString());
        Assert.Equal(2.2m, line.GetProperty("qty").GetDecimal());
        Assert.True(line.GetProperty("scalesWithArea").GetBoolean());
        Assert.Equal(JsonValueKind.Null, line.GetProperty("color").ValueKind);

        // An inactive item leaves both lists (R5, R6).
        var stored = await StockApi.GetItemAsync(owner, item);
        var body = StockApi.ItemBody("مادة جديدة من الفني", min: 5m, active: false);
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{item}", StockApi.Etag(stored), body)).StatusCode);
        var after = await GetAsync(anonymous, Url);
        Assert.False(after.GetProperty("stock").TryGetProperty(item.ToString(), out _));
        Assert.DoesNotContain(after.GetProperty("boms").GetProperty(product.ToString()).GetProperty("lines").EnumerateArray(), l => l.GetProperty("key").GetString() == item.ToString());
    }

    [Fact]
    public async Task S12_6_the_snapshot_has_no_item_name_price_cost_customer_or_order_number()
    {
        using var anonymous = factory.CreateBareClient();

        var text = await (await anonymous.GetAsync(Url)).Content.ReadAsStringAsync();

        foreach (var forbidden in new[] { "cost", "price", "name", "customer", "ORD-", "unit" })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var name in new[] { "بروفايل", "لوح WPC", "فيلم", "مفصلات", "الخليج للبلاستيك", "حشوة", "غراء", "كرتون" })
        {
            Assert.DoesNotContain(name, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task S12_7_a_settings_stock_or_bom_change_shows_in_the_very_next_snapshot()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var primed = await GetAsync(anonymous, Url);
        Assert.Equal(100m, primed.GetProperty("planning").GetProperty("efficiencyPct").GetDecimal());

        var etag = await MasterDataApi.SettingsEtagAsync(owner);
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.SendAsync(owner, HttpMethod.Put, PlanningUrl, etag, Planning())).StatusCode);
        Assert.Equal(90m, (await GetAsync(anonymous, Url)).GetProperty("planning").GetProperty("efficiencyPct").GetDecimal());

        var production = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", await MasterDataApi.SettingsEtagAsync(owner), new { workingDays = new[] { 6, 0, 1 }, hoursPerDay = 9.5 });
        Assert.Equal(HttpStatusCode.OK, production.StatusCode);
        var calendar = await GetAsync(anonymous, Url);
        Assert.Equal([0, 1, 6], calendar.GetProperty("workingDays").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(9.5m, calendar.GetProperty("hoursPerDay").GetDecimal());

        var item = await StockApi.SeedItemAsync(factory, 7);
        var stored = await StockApi.GetItemAsync(owner, item);
        var body = StockApi.ItemBody(stored.GetProperty("name").GetString()!, stored.GetProperty("cost").GetDecimal(), stored.GetProperty("minQty").GetDecimal(), "hardware", "قطعة", materialKey: "hinges");
        body["leadDays"] = 21;
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{item}", StockApi.Etag(stored), body)).StatusCode);
        Assert.Equal(21, (await GetAsync(anonymous, Url)).GetProperty("leadDays").GetProperty("hinges").GetInt32());

        var product = CatalogApi.IdOf(await CatalogApi.ProductAsync(owner, "pvc-plain-door"));
        var extra = await StockApi.AddItemAsync(owner, "مادة إضافية للدفعة");
        await AddToBomAsync(owner, product, extra);
        Assert.Contains((await GetAsync(anonymous, Url)).GetProperty("boms").GetProperty(product.ToString()).GetProperty("lines").EnumerateArray(), l => l.GetProperty("key").GetString() == extra.ToString());
    }

    [Fact]
    public async Task S12_8_the_seeded_snapshot_keeps_every_old_field_and_value_and_adds_the_planning_ones_with_the_old_constants()
    {
        using var anonymous = factory.CreateBareClient();

        var snapshot = await GetAsync(anonymous, Url);

        Assert.Equal(
            ["today", "stock", "minStock", "openOrdersLoad", "stations", "minutesPerDoor", "workingDays", "hoursPerDay", "planning", "leadDays", "boms"],
            snapshot.EnumerateObject().Select(p => p.Name));
        foreach (var key in Rawaq.Domain.Inventory.MaterialKeys.All)
        {
            var qty = await factory.ScalarAsync($"SELECT qty FROM inventory.stock_items WHERE material_key = '{key}'");
            Assert.Equal(decimal.Parse(qty, System.Globalization.CultureInfo.InvariantCulture), snapshot.GetProperty("stock").GetProperty(key).GetDecimal());
        }

        Assert.Equal([0, 1, 2, 3, 4], snapshot.GetProperty("workingDays").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(8m, snapshot.GetProperty("hoursPerDay").GetDecimal());
        var planning = snapshot.GetProperty("planning");
        Assert.Equal(
            ["efficiencyPct", "setupMinutesPerOrder", "waitHours", "reworkPct", "deliveryDays", "bigOrderDoors", "bigOrderDeliveryDays", "minLeadDays", "defaultSupplierLeadDays"],
            planning.EnumerateObject().Select(p => p.Name));
        Assert.Equal([100m, 0m, 0m, 0m, 1m, 30m, 2m, 0m, 5m], planning.EnumerateObject().Select(p => p.Value.GetDecimal()));

        var expected = new Dictionary<string, int>
        {
            ["profile_white"] = 5, ["profile_grey"] = 5, ["board_wpc"] = 12, ["film_walnut"] = 7, ["film_oak"] = 7, ["film_black"] = 7,
            ["hinges"] = 4, ["lock"] = 4, ["handle"] = 6, ["glass"] = 5, ["edge"] = 3,
        };
        Assert.Equal(expected.OrderBy(p => p.Key), snapshot.GetProperty("leadDays").EnumerateObject().Select(p => KeyValuePair.Create(p.Name, p.Value.GetInt32())).OrderBy(p => p.Key));

        var boms = snapshot.GetProperty("boms");
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM catalog.boms b JOIN catalog.products p ON p.id = b.product_id WHERE p.active"), boms.EnumerateObject().Count());
        var plain = boms.GetProperty((await factory.ScalarAsync("SELECT id FROM catalog.products WHERE slug = 'pvc-plain-door'")));
        Assert.Equal(await factory.CountAsync("SELECT width FROM catalog.products WHERE slug = 'pvc-plain-door'"), plain.GetProperty("refWidth").GetInt64());
        Assert.True(plain.GetProperty("minutes").GetProperty("cutting").GetDecimal() > 0);
        var lines = plain.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(10, lines.Count);
        Assert.Equal("profile_white", lines[0].GetProperty("key").GetString());
        Assert.Equal(9.87m, lines[0].GetProperty("qty").GetDecimal());
        Assert.True(lines[0].GetProperty("scalesWithArea").GetBoolean());
        Assert.False(lines.Single(l => l.GetProperty("key").GetString() == "hinges").GetProperty("scalesWithArea").GetBoolean());
        Assert.All(lines.Where(l => !l.GetProperty("key").GetString()!.StartsWith("profile_", StringComparison.Ordinal)), l => Assert.Equal(JsonValueKind.Null, l.GetProperty("color").ValueKind));
        Assert.Equal(
            await factory.CountAsync("SELECT count(*) FROM catalog.bom_lines WHERE scales_with_area"),
            boms.EnumerateObject().Sum(b => b.Value.GetProperty("lines").EnumerateArray().Count(l => l.GetProperty("scalesWithArea").GetBoolean())));
    }

    [Fact]
    public async Task S12_8_the_seeded_boms_have_colour_lines_so_the_wpc_modern_walnut_film_is_for_walnut_only()
    {
        using var anonymous = factory.CreateBareClient();
        var snapshot = await GetAsync(anonymous, Url);

        var modern = snapshot.GetProperty("boms").GetProperty(await factory.ScalarAsync("SELECT id FROM catalog.products WHERE slug = 'wpc-modern-door'"));
        var films = modern.GetProperty("lines").EnumerateArray()
            .Where(l => l.GetProperty("key").GetString()!.StartsWith("film_", StringComparison.Ordinal))
            .Select(l => (Key: l.GetProperty("key").GetString(), Color: l.GetProperty("color").GetString()))
            .ToList();

        Assert.Equal([("film_black", "black"), ("film_oak", "oak"), ("film_walnut", "walnut")], films.Order());
        Assert.Single(films, f => f.Key == "film_walnut");
        Assert.DoesNotContain(modern.GetProperty("lines").EnumerateArray(), l => l.GetProperty("key").GetString()!.StartsWith("profile_", StringComparison.Ordinal));

        // PVC plain (white, lightgrey, beige): profile_grey only for lightgrey, white for the others, no film at all.
        var plain = snapshot.GetProperty("boms").GetProperty(await factory.ScalarAsync("SELECT id FROM catalog.products WHERE slug = 'pvc-plain-door'"));
        var profiles = plain.GetProperty("lines").EnumerateArray()
            .Where(l => l.GetProperty("key").GetString()!.StartsWith("profile_", StringComparison.Ordinal))
            .Select(l => (Key: l.GetProperty("key").GetString(), Color: l.GetProperty("color").GetString()))
            .ToList();
        Assert.Equal([("profile_white", "white"), ("profile_grey", "lightgrey"), ("profile_white", "beige")], profiles);
        Assert.DoesNotContain(plain.GetProperty("lines").EnumerateArray(), l => l.GetProperty("key").GetString()!.StartsWith("film_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task S12_4_a_colour_split_bom_costs_the_same_as_the_uncoloured_one_when_every_colour_has_the_same_quantity()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var plain = CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, "Uncoloured Door", ["white", "oak", "beige"]));
        var split = CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, "Split Door", ["white", "oak", "beige"]));
        var a = await StockApi.AddItemAsync(owner, "مادة أ", 2.000m);
        var b = await StockApi.AddItemAsync(owner, "مادة ب", 0.500m);

        object Body(params (Guid Item, string? Color, decimal Qty, decimal Waste)[] lines) => new
        {
            lines = lines.Select(l => new { itemId = l.Item, qtyPerDoor = l.Qty, wastePct = l.Waste, color = l.Color, scalesWithArea = false }).ToArray(),
            processMinutes = new { cutting = 18, assembly = 30, finishing = 10, packing = 6 },
        };

        var uncoloured = await IdentityApi.JsonAsync(await CatalogApi.PutBomAsync(owner, plain, Body((a, null, 9.4m, 5m), (b, null, 3m, 0m))));
        var coloured = await IdentityApi.JsonAsync(await CatalogApi.PutBomAsync(owner, split, Body((a, "white", 9.4m, 5m), (a, "oak", 9.4m, 5m), (a, "beige", 9.4m, 5m), (b, null, 3m, 0m))));

        Assert.Equal(21.240m, uncoloured.GetProperty("materialCost").GetDecimal());
        Assert.Equal(21.240m, coloured.GetProperty("materialCost").GetDecimal());
        // The per-line cost stays the cost of that line for its own colour.
        Assert.Equal(19.740m, coloured.GetProperty("lines")[0].GetProperty("lineCost").GetDecimal());

        var list = (await CatalogApi.BomsAsync(owner)).EnumerateArray().ToList();
        Assert.Equal(21.240m, list.Single(r => r.GetProperty("productId").GetGuid() == split).GetProperty("materialCost").GetDecimal());
        Assert.Equal(21.240m, list.Single(r => r.GetProperty("productId").GetGuid() == plain).GetProperty("materialCost").GetDecimal());
        var profile = (await CatalogApi.CostProfilesAsync(owner)).EnumerateArray().Single(r => r.GetProperty("productId").GetGuid() == split);
        Assert.Equal(21.240m, profile.GetProperty("bomMaterialCost").GetDecimal());
    }

    private static object BomBody(params (Guid Item, string? Color, bool Scales)[] lines) => new
    {
        lines = lines.Select(l => new { itemId = l.Item, qtyPerDoor = 1m, wastePct = 0m, color = l.Color, scalesWithArea = l.Scales }).ToArray(),
        processMinutes = new { cutting = 18, assembly = 30, finishing = 10, packing = 6 },
    };

    /// <summary>Adds one line for the item to the current BOM of the product (keeping the lines it has).</summary>
    private static async Task AddToBomAsync(HttpClient owner, Guid product, Guid item, decimal qty = 1m, decimal waste = 0m, bool scales = false)
    {
        var bom = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/boms/{product}");
        var lines = bom.GetProperty("lines").EnumerateArray()
            .Select(l => (object)new
            {
                itemId = l.GetProperty("itemId").GetGuid(),
                qtyPerDoor = l.GetProperty("qtyPerDoor").GetDecimal(),
                wastePct = l.GetProperty("wastePct").GetDecimal(),
                color = l.GetProperty("color").GetString(),
                scalesWithArea = l.GetProperty("scalesWithArea").GetBoolean(),
            })
            .Append(new { itemId = item, qtyPerDoor = qty, wastePct = waste, color = (string?)null, scalesWithArea = scales })
            .ToArray();
        var response = await CatalogApi.PutBomAsync(owner, product, new { lines, processMinutes = bom.GetProperty("processMinutes") }, $"\"{bom.GetProperty("version").GetUInt32()}\"");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
