using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>S7.11, S7.12, S7.16 and S7.21: the row locks, the number counters under load, and the ledger invariant.</summary>
[Collection(ApiCollection.Name)]
public sealed class StockConcurrencyTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetCrmAsync();

    private async Task AssertLedgerHoldsAsync()
    {
        Assert.Equal(0, await factory.CountAsync(
            "SELECT count(*) FROM inventory.stock_items i WHERE i.qty <> coalesce((SELECT sum(m.delta) FROM inventory.stock_moves m WHERE m.item_id = i.id), 0)"));
        Assert.Equal(0, await factory.CountAsync(
            "SELECT count(*) FROM (SELECT balance_after, sum(delta) OVER (PARTITION BY item_id ORDER BY at, id) AS running FROM inventory.stock_moves) s WHERE s.balance_after <> s.running"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items WHERE qty < 0"));
        Assert.Equal(0, await factory.CountAsync(
            "SELECT count(*) FROM inventory.stock_items i JOIN LATERAL (SELECT balance_after FROM inventory.stock_moves m WHERE m.item_id = i.id ORDER BY at DESC, id DESC LIMIT 1) l ON true WHERE l.balance_after <> i.qty"));
    }

    [Fact]
    public async Task S7_11_two_vouchers_on_one_item_that_covers_only_one_of_them_issue_one_and_refuse_the_other_and_the_balance_stays_positive()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var item = await StockApi.AddItemAsync(owner, opening: 10m);
        var first = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((item, 8m))));
        var second = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((item, 8m))));

        var results = await Task.WhenAll(
            StockApi.IssueAsync(owner, first.GetProperty("id").GetGuid(), StockApi.Etag(first)),
            StockApi.IssueAsync(owner, second.GetProperty("id").GetGuid(), StockApi.Etag(second)));

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        var refused = Assert.Single(results, r => r.StatusCode != HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("Voucher.Shortage", await IdentityApi.CodeAsync(refused));
        Assert.Equal(2m, await StockApi.QtyAsync(owner, item));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM inventory.stock_moves WHERE item_id = '{item}' AND source = 'voucher-issue'"));
        await AssertLedgerHoldsAsync();
    }

    [Fact]
    public async Task S7_12_vouchers_that_touch_the_same_items_in_opposite_orders_never_deadlock()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var items = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            items.Add(await StockApi.AddItemAsync(owner, $"صنف {i}", opening: 1000m));
        }

        var vouchers = new List<JsonElement>();
        for (var i = 0; i < 24; i++)
        {
            var ordered = i % 2 == 0 ? items : [.. items.AsEnumerable().Reverse()];
            vouchers.Add(await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines([.. ordered.Select(id => (id, 1m))]))));
        }

        var results = await Task.WhenAll(vouchers.Select(v => StockApi.IssueAsync(owner, v.GetProperty("id").GetGuid(), StockApi.Etag(v))));

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        foreach (var item in items)
        {
            Assert.Equal(1000m - 24m, await StockApi.QtyAsync(owner, item));
        }

        await AssertLedgerHoldsAsync();
    }

    [Fact]
    public async Task Concurrent_manual_moves_and_issues_on_the_same_items_all_succeed_and_the_ledger_holds()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ", opening: 500m);
        var b = await StockApi.AddItemAsync(owner, "ب", opening: 500m);
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((b, 5m), (a, 5m))));
        var rng = new Random(5);

        var tasks = Enumerable.Range(0, 30).Select(i =>
        {
            var item = i % 2 == 0 ? a : b;
            return (i % 3) switch
            {
                0 => StockApi.PostMoveAsync(owner, item, "in", rng.Next(1, 20)),
                1 => StockApi.PostMoveAsync(owner, item, "out", rng.Next(1, 20)),
                _ => StockApi.PostMoveAsync(owner, item, "adjust", rng.Next(200, 600)),
            };
        }).ToList();
        tasks.Add(StockApi.IssueAsync(owner, voucher.GetProperty("id").GetGuid(), StockApi.Etag(voucher)));
        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));
        await AssertLedgerHoldsAsync();
    }

    [Fact]
    public async Task S7_16_voucher_and_purchase_order_numbers_are_consecutive_without_gaps_under_twenty_concurrent_creates()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var item = await StockApi.AddItemAsync(owner, opening: 100m);
        var voucherBefore = await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'voucher' AND year = 0");
        var poBefore = await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'purchase-order' AND year = 0");

        var vouchers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((item, 1m))))));
        var orders = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => StockApi.CreatePoAsync(owner, StockApi.PoBody(StockApi.PoLines((item, 1m, 1m))))));
        var voucherNos = new List<string>();
        foreach (var response in vouchers)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            voucherNos.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("no").GetString()!);
        }

        var poNos = new List<string>();
        foreach (var response in orders)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            poNos.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("no").GetString()!);
        }

        Assert.Equal(Enumerable.Range(1, 20).Select(n => $"ISS-{voucherBefore + n:D4}"), voucherNos.Order(StringComparer.Ordinal));
        Assert.Equal(Enumerable.Range(1, 20).Select(n => $"PO-{poBefore + n:D4}"), poNos.Order(StringComparer.Ordinal));
        Assert.Equal(voucherBefore + 20, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'voucher' AND year = 0"));
        Assert.Equal(poBefore + 20, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'purchase-order' AND year = 0"));
    }

    [Fact]
    public async Task S7_21_after_the_seed_and_a_mix_of_moves_vouchers_and_receipts_every_balance_is_the_sum_of_its_deltas()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await AssertLedgerHoldsAsync(); // the seed explains every balance
        var k4 = await StockApi.SeedItemAsync(factory, 4);
        var k9 = await StockApi.SeedItemAsync(factory, 9);
        var rng = new Random(21);
        for (var i = 0; i < 40; i++)
        {
            var item = i % 2 == 0 ? k4 : k9;
            var kind = new[] { "in", "out", "adjust" }[rng.Next(3)];
            Assert.Equal(HttpStatusCode.Created, (await StockApi.PostMoveAsync(owner, item, kind, kind == "adjust" ? rng.Next(0, 300) : rng.Next(1, 100))).StatusCode);
        }

        var sent = await StockApi.GetPoAsync(owner, await StockApi.SeedPoAsync(factory, "PO-0002"));
        Assert.Equal(HttpStatusCode.OK, (await StockApi.PoActionAsync(owner, sent.GetProperty("id").GetGuid(), "receive", StockApi.Etag(sent))).StatusCode);
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((await StockApi.SeedItemAsync(factory, 1), 100m)), issueNow: true));
        Assert.Equal(HttpStatusCode.OK, (await StockApi.CancelVoucherAsync(owner, voucher.GetProperty("id").GetGuid(), StockApi.Etag(voucher))).StatusCode);

        await AssertLedgerHoldsAsync();
    }
}
