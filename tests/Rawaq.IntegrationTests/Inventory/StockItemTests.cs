using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>S7.1 to S7.8, S7.22 and the rest of the stock endpoints: opening balance, moves, the stored balance, protected delete, material keys, the lists, the summary, the export and the permissions.</summary>
[Collection(ApiCollection.Name)]
public sealed class StockItemTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S7_1_an_item_with_an_opening_quantity_has_that_balance_and_one_opening_adjust_move()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await StockApi.CreateItemAsync(owner, StockApi.ItemBody("بروفايل جديد", 2m, 20m, opening: 100m, supplier: " مورد "));
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = item.GetProperty("id").GetGuid();
        var moves = await StockApi.MovesAsync(owner, $"itemId={id}");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/stock/{id}", response.Headers.Location!.ToString());
        Assert.Equal(StockApi.Etag(item), response.Headers.ETag!.ToString());
        Assert.Equal(100m, item.GetProperty("qty").GetDecimal());
        Assert.Equal("ok", item.GetProperty("level").GetString());
        Assert.Equal(200m, item.GetProperty("value").GetDecimal());
        Assert.Equal("مورد", item.GetProperty("supplier").GetString());
        var move = Assert.Single(moves.GetProperty("items").EnumerateArray());
        Assert.Equal("adjust", move.GetProperty("kind").GetString());
        Assert.Equal(100m, move.GetProperty("delta").GetDecimal());
        Assert.Equal(100m, move.GetProperty("qty").GetDecimal());
        Assert.Equal(100m, move.GetProperty("balanceAfter").GetDecimal());
        Assert.Equal("opening", move.GetProperty("source").GetString());
        Assert.Equal("OPEN", move.GetProperty("ref").GetString());
        Assert.Equal(StockApi.Today(), move.GetProperty("date").GetString());
    }

    [Fact]
    public async Task An_item_without_an_opening_quantity_has_zero_and_no_move()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var id = await StockApi.AddItemAsync(owner, "فارغ");
        var item = await StockApi.GetItemAsync(owner, id);

        Assert.Equal(0m, item.GetProperty("qty").GetDecimal());
        Assert.Equal("out", item.GetProperty("level").GetString());
        Assert.Equal(0, (await StockApi.MovesAsync(owner, $"itemId={id}")).GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task S7_2_an_in_then_an_out_keep_the_balance_after_each_move_and_the_ledger_lists_them_newest_first()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, opening: 100m);

        var added = await StockApi.PostMoveAsync(owner, id, "in", 50m, reference: "PO-0099", note: "استلام");
        var taken = await StockApi.PostMoveAsync(owner, id, "out", 30m);
        var addedBody = await added.Content.ReadFromJsonAsync<JsonElement>();
        var takenBody = await taken.Content.ReadFromJsonAsync<JsonElement>();
        var moves = (await StockApi.MovesAsync(owner, $"itemId={id}")).GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Equal(150m, addedBody.GetProperty("move").GetProperty("balanceAfter").GetDecimal());
        Assert.Equal(150m, addedBody.GetProperty("item").GetProperty("qty").GetDecimal());
        Assert.False(addedBody.GetProperty("clamped").GetBoolean());
        Assert.Equal(120m, takenBody.GetProperty("item").GetProperty("qty").GetDecimal());
        Assert.Equal(-30m, takenBody.GetProperty("move").GetProperty("delta").GetDecimal());
        Assert.Equal(120m, await StockApi.QtyAsync(owner, id));
        Assert.Equal(["out", "in", "adjust"], moves.Select(m => m.GetProperty("kind").GetString()));
        Assert.Equal([120m, 150m, 100m], moves.Select(m => m.GetProperty("balanceAfter").GetDecimal()));
        Assert.Equal("PO-0099", moves[1].GetProperty("ref").GetString());
        Assert.Equal("manual", moves[1].GetProperty("source").GetString());
        Assert.Equal("استلام", moves[1].GetProperty("note").GetString());
    }

    [Fact]
    public async Task S7_3_an_adjust_sets_the_new_level_and_stores_the_difference_as_the_delta()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, opening: 120m);

        var response = await StockApi.PostMoveAsync(owner, id, "adjust", 80m);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var same = await StockApi.PostMoveAsync(owner, id, "adjust", 80m);
        var sameBody = await same.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(-40m, body.GetProperty("move").GetProperty("delta").GetDecimal());
        Assert.Equal(80m, body.GetProperty("move").GetProperty("qty").GetDecimal());
        Assert.Equal(80m, body.GetProperty("item").GetProperty("qty").GetDecimal());
        Assert.Equal(0m, sameBody.GetProperty("move").GetProperty("delta").GetDecimal());
        Assert.Equal(80m, await StockApi.QtyAsync(owner, id));
    }

    [Fact]
    public async Task S7_4_a_manual_out_above_the_balance_is_cut_at_zero_and_flagged()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, opening: 120m);

        var response = await StockApi.PostMoveAsync(owner, id, "out", 500m);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(body.GetProperty("clamped").GetBoolean());
        Assert.Equal(-120m, body.GetProperty("move").GetProperty("delta").GetDecimal());
        Assert.Equal(500m, body.GetProperty("move").GetProperty("qty").GetDecimal());
        Assert.Equal(0m, body.GetProperty("move").GetProperty("balanceAfter").GetDecimal());
        Assert.Equal(0m, body.GetProperty("item").GetProperty("qty").GetDecimal());
        Assert.Equal("out", body.GetProperty("item").GetProperty("level").GetString());
        Assert.Equal(0m, await StockApi.QtyAsync(owner, id));
    }

    [Fact]
    public async Task S7_5_editing_an_item_with_a_quantity_is_400_without_if_match_428_and_with_a_stale_etag_412()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, opening: 10m);
        var item = await StockApi.GetItemAsync(owner, id);
        var body = StockApi.ItemBody("اسم جديد", 3m, 5m);

        var withQty = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{id}", StockApi.Etag(item), new { name = "اسم جديد", category = "profile", unit = "متر", minQty = 5, cost = 3, qty = 999 });
        var withOpening = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{id}", StockApi.Etag(item), new { name = "اسم جديد", category = "profile", unit = "متر", minQty = 5, cost = 3, openingQty = 999 });
        var none = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{id}", null, body);
        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{id}", StockApi.Etag(item), body);
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{id}", StockApi.Etag(item), body);
        var created = await StockApi.CreateItemAsync(owner, new { name = "x", category = "profile", unit = "متر", minQty = 1, cost = 1, qty = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, withQty.StatusCode);
        Assert.Equal("StockItem.QtyNotEditable", await IdentityApi.CodeAsync(withQty));
        Assert.Equal("StockItem.QtyNotEditable", await IdentityApi.CodeAsync(withOpening));
        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("StockItem.QtyNotEditable", await IdentityApi.CodeAsync(created));
        var updated = await ok.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("اسم جديد", updated.GetProperty("name").GetString());
        Assert.Equal(10m, updated.GetProperty("qty").GetDecimal());
        Assert.Equal(StockApi.EtagOf(ok), $"\"{updated.GetProperty("version").GetUInt32()}\"");
    }

    [Fact]
    public async Task S7_6_an_item_with_moves_cannot_be_deleted_and_an_unused_one_can()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var used = await StockApi.AddItemAsync(owner, opening: 5m);
        var unused = await StockApi.AddItemAsync(owner);

        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/stock/{used}", StockApi.Etag(await StockApi.GetItemAsync(owner, used)));
        var problem = await IdentityApi.JsonAsync(refused);
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/stock/{unused}", StockApi.Etag(await StockApi.GetItemAsync(owner, unused)));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("StockItem.InUse", problem.GetProperty("code").GetString());
        var usage = problem.GetProperty("usage").EnumerateArray().Single();
        Assert.Equal("stock-moves", usage.GetProperty("source").GetString());
        Assert.Equal(1, usage.GetProperty("n").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/stock/{unused}")).StatusCode);

        var disabled = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{used}", StockApi.Etag(await StockApi.GetItemAsync(owner, used)), StockApi.ItemBody(active: false));
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        Assert.False((await disabled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task S7_7_two_items_cannot_share_a_material_key_and_a_freed_key_can_be_taken()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var seeded = await StockApi.SeedItemAsync(factory, 1);

        var onCreate = await StockApi.CreateItemAsync(owner, StockApi.ItemBody(materialKey: "profile_white"));
        var other = await StockApi.AddItemAsync(owner, "ثاني");
        var onUpdate = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{other}", StockApi.Etag(await StockApi.GetItemAsync(owner, other)), StockApi.ItemBody(materialKey: "profile_white"));
        var unknownKey = await StockApi.CreateItemAsync(owner, StockApi.ItemBody(materialKey: "nope"));
        var freed = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{seeded}", StockApi.Etag(await StockApi.GetItemAsync(owner, seeded)), StockApi.ItemBody(materialKey: null));
        var taken = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/stock/{other}", StockApi.Etag(await StockApi.GetItemAsync(owner, other)), StockApi.ItemBody(materialKey: "profile_white"));

        Assert.Equal(HttpStatusCode.Conflict, onCreate.StatusCode);
        Assert.Equal("StockItem.MaterialKeyTaken", await IdentityApi.CodeAsync(onCreate));
        Assert.Equal(HttpStatusCode.Conflict, onUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownKey.StatusCode);
        Assert.Equal(HttpStatusCode.OK, freed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, taken.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items WHERE material_key = 'profile_white'"));
    }

    [Fact]
    public async Task S7_8_the_low_list_has_the_four_low_seed_items_and_a_stopped_item_does_not_appear()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var low = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/low");
        var names = low.EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();
        var k9 = await StockApi.SeedItemAsync(factory, 9);
        await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{k9}", StockApi.Etag(await StockApi.GetItemAsync(owner, k9)), StockApi.ItemBody("مقبض ألمنيوم", 2.4m, 150m, "hardware", "قطعة", "أدوات الشرق", "handle", false));
        var after = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/low?limit=2");

        Assert.Equal(
            new[] { "بروفايل PVC رمادي", "فيلم تكسية جوزي", "فيلم تكسية أسود", "مقبض ألمنيوم" }.Order(StringComparer.Ordinal),
            names.OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal("فيلم تكسية جوزي", names[0]); // the empty one first (qty / min = 0)
        Assert.Equal(2, after.GetArrayLength());
        Assert.DoesNotContain(after.EnumerateArray(), i => i.GetProperty("name").GetString() == "مقبض ألمنيوم");
        var all = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/low?limit=50");
        Assert.Equal(3, all.GetArrayLength());
    }

    [Fact]
    public async Task The_list_filters_by_level_category_supplier_search_and_sorts_and_pages()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var all = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?pageSize=200");
        var out0 = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?level=out");
        var low = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?level=low&sort=qty");
        var ok = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?level=ok");
        var glass = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?category=glass");
        var supplier = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?supplier={Uri.EscapeDataString("ديكور بلس")}");
        var search = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?q={Uri.EscapeDataString("المنيوم")}");
        var bySupplierSearch = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?q={Uri.EscapeDataString("الشرق")}");
        var byValue = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?sort=-value&pageSize=3");
        var paged = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?pageSize=5&page=3");

        Assert.Equal(14, all.GetProperty("total").GetInt32());
        Assert.Equal(["فيلم تكسية جوزي"], out0.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.Equal(3, low.GetProperty("total").GetInt32());
        Assert.Equal([55m, 95m, 420m], low.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("qty").GetDecimal()));
        Assert.Equal(10, ok.GetProperty("total").GetInt32());
        Assert.Equal(1, glass.GetProperty("total").GetInt32());
        Assert.Equal(3, supplier.GetProperty("total").GetInt32());
        Assert.Equal(1, search.GetProperty("total").GetInt32());
        Assert.Equal(3, bySupplierSearch.GetProperty("total").GetInt32());
        Assert.Equal("بروفايل PVC أبيض", byValue.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(2590m, byValue.GetProperty("items")[0].GetProperty("value").GetDecimal());
        Assert.Equal(4, paged.GetProperty("items").GetArrayLength());
        Assert.Equal(3, paged.GetProperty("page").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{StockApi.Stock}?level=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{StockApi.Stock}?sort=color")).StatusCode);
    }

    [Fact]
    public async Task The_summary_counts_the_items_adds_up_the_value_and_counts_the_low_and_out_active_ones()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var expected = await factory.ScalarAsync("SELECT sum(round(qty * cost, 3))::text FROM inventory.stock_items");

        var summary = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/summary");
        var suppliers = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/suppliers");

        Assert.Equal(14, summary.GetProperty("count").GetInt32());
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), summary.GetProperty("value").GetDecimal());
        Assert.Equal(3, summary.GetProperty("low").GetInt32());
        Assert.Equal(1, summary.GetProperty("out").GetInt32());
        Assert.Equal(5, suppliers.GetArrayLength());
        Assert.Equal(suppliers.EnumerateArray().Select(s => s.GetString()!).Order(StringComparer.Ordinal), suppliers.EnumerateArray().Select(s => s.GetString()!).OrderBy(s => s, StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_validation_reports_each_field_and_the_category_must_exist_and_be_active()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var empty = await StockApi.CreateItemAsync(owner, new { name = "", category = "", unit = "", minQty = -1, cost = 1.2345 });
        var problem = await IdentityApi.JsonAsync(empty);
        var unknown = await StockApi.CreateItemAsync(owner, StockApi.ItemBody(category: "nope"));
        await factory.ExecuteAsync("UPDATE masterdata.lookups SET active = false WHERE kind = 'stock-category' AND code = 'glass'");
        var inactive = await StockApi.CreateItemAsync(owner, StockApi.ItemBody(category: "glass"));
        var tooMuch = await StockApi.CreateItemAsync(owner, StockApi.ItemBody(opening: 1.0005m));

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var errors = problem.GetProperty("errors");
        foreach (var field in new[] { "name", "category", "unit", "minQty", "cost" })
        {
            Assert.True(errors.TryGetProperty(field, out _), field);
        }

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("StockItem.UnknownCategory", await IdentityApi.CodeAsync(unknown));
        Assert.Equal("StockItem.InactiveCategory", await IdentityApi.CodeAsync(inactive));
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);
    }

    [Fact]
    public async Task The_move_rules_a_quantity_a_date_a_kind_a_stopped_item_and_an_unknown_item()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, opening: 10m);
        var stopped = await StockApi.AddItemAsync(owner, "موقوف", active: false);

        var zero = await StockApi.PostMoveAsync(owner, id, "in", 0m);
        var negative = await StockApi.PostMoveAsync(owner, id, "adjust", -1m);
        var decimals = await StockApi.PostMoveAsync(owner, id, "in", 1.2345m);
        var future = await StockApi.PostMoveAsync(owner, id, "in", 1m, StockApi.DaysFromToday(2));
        var tomorrow = await StockApi.PostMoveAsync(owner, id, "in", 1m, StockApi.DaysFromToday(1));
        var longRef = await StockApi.PostMoveAsync(owner, id, "in", 1m, reference: new string('r', 41));
        var inactive = await StockApi.PostMoveAsync(owner, stopped, "in", 1m);
        var missing = await StockApi.PostMoveAsync(owner, Guid.NewGuid(), "in", 1m);
        var noKind = await owner.PostAsJsonAsync(StockApi.Moves, new { itemId = id, qty = 1, date = StockApi.Today() });
        var badKind = await owner.PostAsJsonAsync(StockApi.Moves, new { itemId = id, kind = "sideways", qty = 1, date = StockApi.Today() });

        Assert.Equal("StockMove.InvalidQty", await IdentityApi.CodeAsync(zero));
        Assert.Equal("StockMove.InvalidQty", await IdentityApi.CodeAsync(negative));
        Assert.Equal("StockMove.InvalidQty", await IdentityApi.CodeAsync(decimals));
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.Equal("StockMove.InvalidDate", await IdentityApi.CodeAsync(future));
        Assert.Equal(HttpStatusCode.Created, tomorrow.StatusCode);
        Assert.Equal("StockMove.InvalidText", await IdentityApi.CodeAsync(longRef));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
        Assert.Equal("StockItem.Inactive", await IdentityApi.CodeAsync(inactive));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noKind.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badKind.StatusCode);
        Assert.Equal(11m, await StockApi.QtyAsync(owner, id));
    }

    [Fact]
    public async Task S7_22_a_cached_list_shows_the_new_balance_right_after_a_move_and_the_item_etag_changes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner, "مخزّن", opening: 40m);
        var listBefore = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?pageSize=200");
        var summaryBefore = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/summary");
        var etagBefore = await IdentityApi.EtagAsync(owner, $"{StockApi.Stock}/{id}");
        var movesBefore = await StockApi.MovesAsync(owner, $"itemId={id}");
        var reads = factory.Sql.Count;
        await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?pageSize=200");
        Assert.Equal(reads, factory.Sql.Count); // the second read came from the cache

        Assert.Equal(HttpStatusCode.Created, (await StockApi.PostMoveAsync(owner, id, "in", 10m)).StatusCode);
        var listAfter = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}?pageSize=200");
        var summaryAfter = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/summary");
        var movesAfter = await StockApi.MovesAsync(owner, $"itemId={id}");

        decimal QtyIn(JsonElement list) => list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == id).GetProperty("qty").GetDecimal();
        Assert.Equal(40m, QtyIn(listBefore));
        Assert.Equal(50m, QtyIn(listAfter));
        Assert.Equal(summaryBefore.GetProperty("value").GetDecimal() + 15m, summaryAfter.GetProperty("value").GetDecimal());
        Assert.NotEqual(etagBefore, await IdentityApi.EtagAsync(owner, $"{StockApi.Stock}/{id}"));
        Assert.Equal(1, movesBefore.GetProperty("items").GetArrayLength());
        Assert.Equal(2, movesAfter.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task The_export_is_a_csv_with_a_bom_the_list_filters_and_the_export_permission()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "stock.view");
        using var viewer = factory.ClientFor(viewerId);

        var response = await owner.GetAsync($"{StockApi.Stock}/export?level=low&sort=qty");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var text = Encoding.UTF8.GetString(bytes);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = text.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("\"name\",\"category\",\"unit\",\"qty\",\"min\",\"level\",\"cost\",\"value\",\"supplier\",\"active\"", lines[0]);
        Assert.Equal(4, lines.Length);
        Assert.Equal("\"مقبض ألمنيوم\",\"hardware\",\"قطعة\",\"55\",\"150\",\"low\",\"2.4\",\"132\",\"أدوات الشرق\",\"yes\"", lines[1]);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync($"{StockApi.Stock}/export")).StatusCode);
    }

    [Fact]
    public async Task The_permissions_view_create_edit_and_delete_are_separate()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.AddItemAsync(owner);
        var viewerId = Guid.CreateVersion7();
        var editorId = Guid.CreateVersion7();
        var nobodyId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "stock.view");
        factory.Permissions.Grant(editorId, "stock.edit");
        using var viewer = factory.ClientFor(viewerId);
        using var editor = factory.ClientFor(editorId);
        using var nobody = factory.ClientFor(nobodyId);

        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(StockApi.Stock)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync($"{StockApi.Stock}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(StockApi.Moves)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StockApi.CreateItemAsync(viewer, StockApi.ItemBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StockApi.PostMoveAsync(viewer, id, "in", 1m)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await StockApi.PostMoveAsync(editor, id, "in", 1m)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.GetAsync(StockApi.Stock)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(editor, HttpMethod.Delete, $"{StockApi.Stock}/{id}", "\"1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync($"{StockApi.Stock}/low")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateBareClient().GetAsync(StockApi.Stock)).StatusCode);
    }

    [Fact]
    public async Task The_stock_category_lookup_counts_its_items_and_a_used_category_cannot_be_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var lookups = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups?kind=stock-category");
        var glass = lookups.EnumerateArray().Single(l => l.GetProperty("code").GetString() == "glass");

        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/lookups/{glass.GetProperty("id").GetGuid()}", $"\"{glass.GetProperty("version").GetUInt32()}\"");
        var problem = await IdentityApi.JsonAsync(refused);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "stock-items" && u.GetProperty("n").GetInt32() == 1);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'stock-category' AND code = 'glass'"));
    }

    [Fact]
    public void The_seed_catalog_has_the_fourteen_items_with_the_eleven_distinct_material_keys()
    {
        Assert.Equal(14, InventorySeedCatalog.Items.Count);
        Assert.Equal(11, InventorySeedCatalog.Items.Select(i => i.MaterialKey).OfType<string>().Distinct().Count());
    }
}
