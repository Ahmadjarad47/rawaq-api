using System.Net;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;

namespace Rawaq.IntegrationTests.MarginWatch;

/// <summary>S23.1 to S23.4 and S23.17: the price history of the materials (R9, R10, R16) and the two history reads.</summary>
[Collection(ApiCollection.Name)]
public sealed class CostChangeTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => MarginApi.ResetAsync(factory);

    public Task DisposeAsync() => MarginApi.CleanUpAsync(factory);

    private async Task<HttpClient> OwnerAsync() => await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    [Fact]
    public async Task S23_1_changing_the_cost_from_2_to_2_5_writes_one_row_with_old_new_manual_source_and_the_user()
    {
        using var owner = await OwnerAsync();
        var item = await MarginApi.ItemAsync(owner, "مادة السعر", 2.000m);
        var stored = await StockApi.GetItemAsync(owner, item);

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{item}", StockApi.Etag(stored), StockApi.ItemBody("مادة السعر", 2.500m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await IdentityApi.JsonAsync(response)).GetProperty("costChanged").GetBoolean());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes"));
        Assert.Equal("2.000", await factory.ScalarAsync($"SELECT old_cost::text FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
        Assert.Equal("2.500", await factory.ScalarAsync($"SELECT new_cost::text FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
        Assert.Equal("manual", await factory.ScalarAsync($"SELECT source FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
        Assert.Equal((await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail)).ToString(), await factory.ScalarAsync($"SELECT changed_by::text FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
    }

    [Fact]
    public async Task S23_2_editing_the_item_without_touching_the_cost_writes_no_row()
    {
        using var owner = await OwnerAsync();
        var item = await MarginApi.ItemAsync(owner, "مادة بنفس السعر", 2.000m);
        var stored = await StockApi.GetItemAsync(owner, item);

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{item}", StockApi.Etag(stored), StockApi.ItemBody("اسم جديد", 2.000m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await IdentityApi.JsonAsync(response)).GetProperty("costChanged").GetBoolean());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes"));
    }

    [Fact]
    public async Task S23_3_receiving_a_purchase_order_with_cost_from_receipt_sets_the_cost_to_the_line_price_and_writes_a_po_receive_row()
    {
        using var owner = await OwnerAsync();
        var item = await MarginApi.ItemAsync(owner, "مادة الاستلام", 2.000m);
        var same = await MarginApi.ItemAsync(owner, "مادة بنفس سعر الأمر", 1.500m);
        var po = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((item, 10m, 2.600m), (same, 5m, 1.500m))));
        var id = po.GetProperty("id").GetGuid();
        var sent = await StockApi.PoActionAsync(owner, id, "send", StockApi.Etag(po));
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);

        var received = await StockApi.PoActionAsync(owner, id, "receive", StockApi.EtagOf(sent));

        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        var body = await IdentityApi.JsonAsync(received);
        Assert.True(body.GetProperty("costChanged").GetBoolean());
        Assert.Equal(2.600m, (await StockApi.GetItemAsync(owner, item)).GetProperty("cost").GetDecimal());
        Assert.Equal(1.500m, (await StockApi.GetItemAsync(owner, same)).GetProperty("cost").GetDecimal());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes"));
        Assert.Equal("po-receive", await factory.ScalarAsync($"SELECT source FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
        Assert.Equal(body.GetProperty("no").GetString(), await factory.ScalarAsync($"SELECT source_ref FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
        Assert.Equal(id.ToString(), await factory.ScalarAsync($"SELECT source_id::text FROM inventory.cost_changes WHERE stock_item_id = '{item}'"));
    }

    [Fact]
    public async Task S23_4_with_cost_from_receipt_off_the_receipt_leaves_the_cost_and_writes_no_row()
    {
        using var owner = await OwnerAsync();
        await factory.ExecuteAsync("UPDATE masterdata.settings SET cost_from_receipt = false");
        var item = await MarginApi.ItemAsync(owner, "مادة الاستلام بدون تحديث", 2.000m);
        var po = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((item, 10m, 2.600m))));
        var id = po.GetProperty("id").GetGuid();
        var sent = await StockApi.PoActionAsync(owner, id, "send", StockApi.Etag(po));

        var received = await StockApi.PoActionAsync(owner, id, "receive", StockApi.EtagOf(sent));

        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        Assert.False((await IdentityApi.JsonAsync(received)).GetProperty("costChanged").GetBoolean());
        Assert.Equal(2.000m, (await StockApi.GetItemAsync(owner, item)).GetProperty("cost").GetDecimal());
        Assert.Equal(10m, (await StockApi.GetItemAsync(owner, item)).GetProperty("qty").GetDecimal());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes"));
    }

    [Fact]
    public async Task The_cost_history_of_an_item_lists_the_newest_change_first_with_the_percentage_and_the_user_name()
    {
        using var owner = await OwnerAsync();
        var item = await MarginApi.ItemAsync(owner, "مادة التاريخ", 2.000m);
        await MarginApi.ChangeCostAsync(owner, item, "مادة التاريخ", 2.500m);
        await MarginApi.ChangeCostAsync(owner, item, "مادة التاريخ", 2.250m);

        var response = await owner.GetAsync($"{StockApi.Stock}/{item}/cost-history");
        var page = await IdentityApi.JsonAsync(response);
        var rows = page.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal([2.250m, 2.500m], rows.Select(r => r.GetProperty("newCost").GetDecimal()));
        Assert.Equal(-10m, rows[0].GetProperty("changePct").GetDecimal());
        Assert.Equal(25m, rows[1].GetProperty("changePct").GetDecimal());
        Assert.Equal("manual", rows[0].GetProperty("source").GetString());
        Assert.False(string.IsNullOrEmpty(rows[0].GetProperty("changedByName").GetString()));
    }

    [Fact]
    public async Task S23_17_the_cost_history_of_an_unknown_item_is_404()
    {
        using var owner = await OwnerAsync();

        var response = await owner.GetAsync($"{StockApi.Stock}/{Guid.CreateVersion7()}/cost-history");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("StockItem.NotFound", await IdentityApi.CodeAsync(response));
    }

    [Fact]
    public async Task The_global_history_lists_every_material_and_filters_by_date()
    {
        using var owner = await OwnerAsync();
        var a = await MarginApi.ItemAsync(owner, "مادة أ", 1.000m);
        var b = await MarginApi.ItemAsync(owner, "مادة ب", 4.000m);
        await MarginApi.ChangeCostAsync(owner, a, "مادة أ", 1.100m);
        await MarginApi.ChangeCostAsync(owner, b, "مادة ب", 3.800m);
        await factory.ExecuteAsync($"UPDATE inventory.cost_changes SET changed_at = now() - interval '10 days' WHERE stock_item_id = '{a}'");

        var all = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/cost-changes"));
        var recent = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/insights/cost-changes?from={StockApi.DaysFromToday(-2)}&to={StockApi.Today()}"));
        var bad = await owner.GetAsync($"/api/v1/insights/cost-changes?from={StockApi.Today()}&to={StockApi.DaysFromToday(-3)}");

        Assert.Equal(["مادة ب", "مادة أ"], all.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("itemName").GetString()));
        Assert.Equal(["مادة ب"], recent.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("itemName").GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task S23_15_the_history_reads_need_accounting_view()
    {
        var nobody = Guid.CreateVersion7();
        using var denied = factory.ClientFor(nobody);
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync($"{StockApi.Stock}/{Guid.CreateVersion7()}/cost-history")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync("/api/v1/insights/cost-changes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/insights/cost-changes")).StatusCode);
    }
}
