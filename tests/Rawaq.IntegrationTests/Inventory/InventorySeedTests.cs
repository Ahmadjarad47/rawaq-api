using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>Spec 07 section 6 (the development seed), the database constraints and indexes of section 2, and the EXPLAIN checks that the list queries use them.</summary>
[Collection(ApiCollection.Name)]
public sealed class InventorySeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    [Fact]
    public async Task The_fourteen_items_match_the_front_end_seed_with_the_material_keys_of_the_eta_map()
    {
        Assert.Equal(14, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items"));
        Assert.Equal("1850.000|600.000|1.400|الخليج للبلاستيك|profile_white|متر|profile", await factory.ScalarAsync(
            "SELECT qty || '|' || min_qty || '|' || cost || '|' || supplier || '|' || material_key || '|' || unit || '|' || category FROM inventory.stock_items WHERE name = 'بروفايل PVC أبيض'"));
        Assert.Equal("0.000", await factory.ScalarAsync("SELECT qty FROM inventory.stock_items WHERE name = 'فيلم تكسية جوزي'"));
        Assert.Equal(11, await factory.CountAsync("SELECT count(material_key) FROM inventory.stock_items"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items WHERE material_key IS NULL AND supplier IS NULL"));
        Assert.Equal("edge", await factory.ScalarAsync("SELECT material_key FROM inventory.stock_items WHERE name = 'شريط حافة PVC'"));
        Assert.Equal("stock-category", await factory.ScalarAsync("SELECT DISTINCT category_kind FROM inventory.stock_items"));
    }

    [Fact]
    public async Task The_ledger_has_an_opening_move_per_item_the_manual_moves_the_voucher_issues_and_the_receipt_and_explains_every_balance()
    {
        Assert.Equal(20, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves"));
        Assert.Equal(14, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves WHERE source = 'opening' AND ref = 'OPEN' AND kind = 'adjust'"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves WHERE source = 'manual'"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves WHERE source = 'voucher-issue' AND kind = 'out'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves WHERE source = 'po-receive' AND ref = 'PO-0001'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items i WHERE i.qty <> (SELECT sum(delta) FROM inventory.stock_moves m WHERE m.item_id = i.id)"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM (SELECT balance_after, sum(delta) OVER (PARTITION BY item_id ORDER BY at, id) AS running FROM inventory.stock_moves) s WHERE s.balance_after <> s.running"));
        Assert.Equal(135m, await factory.CountAsync("SELECT delta FROM inventory.stock_moves m JOIN inventory.stock_items i ON i.id = m.item_id WHERE m.source = 'opening' AND i.name = 'مقبض ألمنيوم'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves WHERE source = 'voucher-issue' AND ref = 'ISS-0007' AND note IS NOT NULL AND source_id IS NOT NULL"));
    }

    [Fact]
    public async Task The_vouchers_and_purchase_orders_are_the_seed_ones_tied_to_the_orders_and_the_counters_are_at_nine_and_three()
    {
        Assert.Equal("issued|مستودع|true", await factory.ScalarAsync("SELECT status || '|' || issued_by || '|' || (issued_at IS NOT NULL) FROM inventory.vouchers WHERE no = 'ISS-0007'"));
        Assert.Equal("draft", await factory.ScalarAsync("SELECT status FROM inventory.vouchers WHERE no = 'ISS-0009'"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM inventory.vouchers v JOIN sales.orders o ON o.id = v.order_id WHERE (v.no = 'ISS-0007' AND o.order_no LIKE '%-00004') OR (v.no = 'ISS-0008' AND o.order_no LIKE '%-00006') OR (v.no = 'ISS-0009' AND o.order_no LIKE '%-00011')"));
        Assert.Equal(5, await factory.CountAsync("SELECT count(*) FROM inventory.voucher_lines"));
        Assert.Equal("received|620.000|الخليج للبلاستيك", await factory.ScalarAsync("SELECT status || '|' || total || '|' || supplier FROM inventory.purchase_orders WHERE no = 'PO-0001'"));
        Assert.Equal("sent|1240.000", await factory.ScalarAsync("SELECT status || '|' || total FROM inventory.purchase_orders WHERE no = 'PO-0002'"));
        Assert.Equal("draft|1319.500", await factory.ScalarAsync("SELECT status || '|' || total FROM inventory.purchase_orders WHERE no = 'PO-0003'"));
        Assert.Equal(5, await factory.CountAsync("SELECT count(*) FROM inventory.po_lines"));
        Assert.Equal(9, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'voucher' AND year = 0"));
        Assert.Equal(3, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'purchase-order' AND year = 0"));
        Assert.Equal(81, await factory.CountAsync("SELECT count(*) FROM catalog.bom_lines"));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing_while_the_tables_are_not_empty()
    {
        await factory.Services.SeedInventoryAsync();
        await factory.Services.SeedInventoryAsync();

        Assert.Equal(14, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items"));
        Assert.Equal(20, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM inventory.vouchers"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM inventory.purchase_orders"));
        Assert.Equal(81, await factory.CountAsync("SELECT count(*) FROM catalog.bom_lines"));
    }

    [Fact]
    public async Task The_database_refuses_a_negative_balance_a_wrong_category_a_bad_key_a_bad_ledger_row_and_the_broken_voucher_and_order_rules()
    {
        var item = await factory.ScalarAsync("SELECT id FROM inventory.stock_items WHERE name = 'غراء صناعي'");
        var voucher = await factory.ScalarAsync("SELECT id FROM inventory.vouchers WHERE no = 'ISS-0009'");
        var po = await factory.ScalarAsync("SELECT id FROM inventory.purchase_orders WHERE no = 'PO-0003'");
        const string insertItem = "INSERT INTO inventory.stock_items (id, name, category, category_kind, unit, qty, min_qty, cost, active, material_key, created_at) VALUES (gen_random_uuid(), ";
        const string insertMove = "INSERT INTO inventory.stock_moves (id, item_id, kind, qty, delta, balance_after, on_date, at, source) VALUES (gen_random_uuid(), ";

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.stock_items SET qty = -1 WHERE id = '{item}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.stock_items SET cost = -1 WHERE id = '{item}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.stock_items SET min_qty = -1 WHERE id = '{item}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertItem + "'x', 'profile', 'door-color', 'متر', 0, 0, 0, true, null, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertItem + "'x', 'nope', 'stock-category', 'متر', 0, 0, 0, true, null, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertItem + "'x', 'profile', 'stock-category', 'متر', 0, 0, 0, true, 'wood', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertItem + "'x', 'profile', 'stock-category', 'متر', 0, 0, 0, true, 'edge', now())")); // the key is taken
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertItem + "'', 'profile', 'stock-category', 'متر', 0, 0, 0, true, null, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertMove + $"'{item}', 'sideways', 1, 1, 1, current_date, now(), 'manual')"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertMove + $"'{item}', 'in', 1, 1, 1, current_date, now(), 'robot')"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertMove + $"'{item}', 'in', 1, -1, 1, current_date, now(), 'manual')")); // an in that takes
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertMove + $"'{item}', 'out', 1, 1, 1, current_date, now(), 'manual')")); // an out that adds
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertMove + $"'{item}', 'adjust', 1, 1, -1, current_date, now(), 'manual')")); // a negative balance
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insertMove + $"'{Guid.NewGuid()}', 'in', 1, 1, 1, current_date, now(), 'manual')")); // an item that is not there
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.vouchers SET status = 'issued', issued_at = NULL WHERE id = '{voucher}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.vouchers SET status = 'cancelled', cancelled_at = NULL WHERE id = '{voucher}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.vouchers SET status = 'closed' WHERE id = '{voucher}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("UPDATE inventory.vouchers SET no = 'ISS-0007' WHERE no = 'ISS-0009'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO inventory.voucher_lines (voucher_id, item_id, qty, line_no) VALUES ('{voucher}', '{item}', 0, 9)"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO inventory.voucher_lines (voucher_id, item_id, qty, line_no) VALUES ('{voucher}', (SELECT id FROM inventory.stock_items WHERE name = 'لوح WPC خام 2.4م'), 1, 9)")); // the item is already on the voucher
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.purchase_orders SET expected_date = po_date - 1 WHERE id = '{po}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.purchase_orders SET status = 'sent', supplier = '  ' WHERE id = '{po}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE inventory.purchase_orders SET status = 'lost' WHERE id = '{po}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO inventory.po_lines (po_id, item_id, qty, unit_cost, line_no) VALUES ('{po}', '{item}', 0, 1, 9)"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO inventory.po_lines (po_id, item_id, qty, unit_cost, line_no) VALUES ('{po}', '{item}', 1, -1, 9)"));
        Assert.Equal(14, await factory.CountAsync("SELECT count(*) FROM inventory.stock_items"));
    }

    [Fact]
    public async Task The_restrict_keys_protect_an_item_with_moves_a_voucher_order_and_a_lookup_in_use()
    {
        var itemWithMoves = await factory.ScalarAsync("SELECT item_id FROM inventory.stock_moves LIMIT 1");
        var order = await factory.ScalarAsync("SELECT order_id FROM inventory.vouchers WHERE no = 'ISS-0007'");

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM inventory.stock_items WHERE id = '{itemWithMoves}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM sales.orders WHERE id = '{order}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM masterdata.lookups WHERE kind = 'stock-category' AND code = 'glass'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM inventory.stock_items WHERE name = 'مفصلات ستانلس'")); // used by the seed BOMs and a voucher line
    }

    [Fact]
    public async Task The_indexes_of_the_spec_exist_and_the_partial_ones_carry_their_condition()
    {
        var indexes = (await Rows("SELECT indexname || '|' || indexdef FROM pg_indexes WHERE schemaname = 'inventory'")).ToDictionary(r => r.Split('|', 2)[0], r => r.Split('|', 2)[1]);

        foreach (var name in new[]
        {
            "ix_stock_items_low", "ix_stock_items_category", "ux_stock_items_material_key", "ix_stock_items_supplier", "ix_stock_items_name_search",
            "ix_stock_moves_item_at", "brin_stock_moves_at", "ix_stock_moves_source", "ix_stock_moves_at_id", "ix_stock_moves_ref",
            "ux_vouchers_no", "ux_purchase_orders_no", "ix_vouchers_status_date", "ix_vouchers_order", "ix_voucher_lines_item",
            "ix_purchase_orders_open", "ix_po_lines_item",
        })
        {
            Assert.True(indexes.ContainsKey(name), name);
        }

        Assert.Contains("active AND (qty <= min_qty)", indexes["ix_stock_items_low"], StringComparison.Ordinal);
        Assert.Contains("(qty, min_qty)", indexes["ix_stock_items_low"], StringComparison.Ordinal);
        Assert.Contains("USING brin (at)", indexes["brin_stock_moves_at"], StringComparison.Ordinal);
        Assert.Contains("lower(", indexes["ix_stock_items_supplier"], StringComparison.Ordinal);
        Assert.Contains("supplier IS NOT NULL", indexes["ix_stock_items_supplier"], StringComparison.Ordinal);
        Assert.Contains("UNIQUE", indexes["ux_stock_items_material_key"], StringComparison.Ordinal);
        Assert.Contains("material_key IS NOT NULL", indexes["ux_stock_items_material_key"], StringComparison.Ordinal);
        Assert.Contains("status", indexes["ix_purchase_orders_open"], StringComparison.Ordinal);
        Assert.Contains("'draft'", indexes["ix_purchase_orders_open"], StringComparison.Ordinal);
        Assert.Contains("order_id IS NOT NULL", indexes["ix_vouchers_order"], StringComparison.Ordinal);
        Assert.Contains("(item_id, at DESC, id DESC)", indexes["ix_stock_moves_item_at"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_low_list_and_the_item_history_and_the_open_orders_use_their_indexes_on_big_tables()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var itemId = Guid.Parse(await factory.ScalarAsync("SELECT id FROM inventory.stock_items WHERE name = 'غراء صناعي'"));
        await factory.ExecuteAsync("""
            INSERT INTO inventory.stock_items (id, name, category, category_kind, unit, qty, min_qty, cost, active, created_at)
            SELECT gen_random_uuid(), 'صنف ' || g, 'profile', 'stock-category', 'متر', CASE WHEN g % 1000 = 0 THEN 1 ELSE 500 END, 10, 1, true, now()
            FROM generate_series(1, 60000) g;
            """);
        await factory.ExecuteAsync($"""
            INSERT INTO inventory.stock_moves (id, item_id, kind, qty, delta, balance_after, on_date, at, source)
            SELECT gen_random_uuid(), i.id, 'in', 1, 1, g, current_date, now() - (i.rn * 100 + g) * interval '1 second', 'manual'
            FROM (SELECT id, row_number() OVER (ORDER BY id) AS rn FROM inventory.stock_items LIMIT 2000) i CROSS JOIN generate_series(1, 60) g;
            INSERT INTO inventory.purchase_orders (id, no, supplier, po_date, expected_date, status, total, created_at)
            SELECT gen_random_uuid(), 'PO-9' || lpad(g::text, 6, '0'), 'مورد', current_date - 30, current_date - 20, 'received', 1, now() FROM generate_series(1, 50000) g;
            INSERT INTO inventory.po_lines (po_id, item_id, qty, unit_cost, line_no)
            SELECT p.id, '{itemId}', 1, 1, 1 FROM inventory.purchase_orders p WHERE p.no LIKE 'PO-9%';
            """);
        foreach (var table in new[] { "stock_items", "stock_moves", "purchase_orders", "po_lines" })
        {
            await factory.ExecuteAsync($"VACUUM ANALYZE inventory.{table}");
        }

        var historyItem = Guid.Parse(await factory.ScalarAsync("SELECT item_id FROM inventory.stock_moves GROUP BY item_id HAVING count(*) = 60 LIMIT 1")); // one of 2,000 items with 60 moves each
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["stock", "stock-moves", "purchase-orders"]);
        factory.Sql.Capture = true;
        var low = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Stock}/low?limit=20");
        var history = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Moves}?itemId={historyItem}&limit=50");
        var suggestions = await owner.GetAsync($"{StockApi.PurchaseOrders}/suggestions");
        factory.Sql.Capture = false;

        Assert.True(low.GetArrayLength() >= 20);
        Assert.Equal(50, history.GetProperty("items").GetArrayLength());
        Assert.True(history.GetProperty("hasMore").GetBoolean());
        Assert.True(suggestions.IsSuccessStatusCode);

        var lowPlan = await PlanOfAsync(c => c.Text.Contains("FROM inventory.stock_items AS s", StringComparison.Ordinal) && c.Text.Contains("s.qty <= s.min_qty", StringComparison.Ordinal) && c.Text.Contains("LIMIT", StringComparison.Ordinal));
        var historyPlan = await PlanOfAsync(c => c.Text.Contains("FROM inventory.stock_moves AS s", StringComparison.Ordinal) && c.Text.Contains("s.item_id = @itemId", StringComparison.Ordinal));
        var openPlan = await PlanOfAsync(c => c.Text.Contains("FROM inventory.po_lines AS p", StringComparison.Ordinal) && c.Text.Contains("purchase_orders", StringComparison.Ordinal));

        Assert.True(lowPlan.Contains("ix_stock_items_low", StringComparison.Ordinal), lowPlan);
        Assert.DoesNotContain("Seq Scan on stock_items", lowPlan, StringComparison.Ordinal);
        Assert.True(historyPlan.Contains("ix_stock_moves_item_at", StringComparison.Ordinal), historyPlan);
        Assert.DoesNotContain("Seq Scan on stock_moves", historyPlan, StringComparison.Ordinal);
        Assert.DoesNotContain("Sort", historyPlan, StringComparison.Ordinal);
        // The on-order read goes by the item (ix_po_lines_item) or by the open orders (ix_purchase_orders_open): either way no scan of the 50,000 received orders.
        Assert.True(openPlan.Contains("ix_purchase_orders_open", StringComparison.Ordinal) || openPlan.Contains("ix_po_lines_item", StringComparison.Ordinal), openPlan);
        Assert.DoesNotContain("Seq Scan on purchase_orders", openPlan, StringComparison.Ordinal);
        Assert.DoesNotContain("Seq Scan on po_lines", openPlan, StringComparison.Ordinal);
    }

    private async Task<List<string>> Rows(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var list = new List<string>();
        while (await reader.ReadAsync())
        {
            list.Add(reader.GetString(0));
        }

        return list;
    }

    /// <summary>The EXPLAIN of every captured statement the predicate selects, replayed with the parameters the API really sent.</summary>
    private async Task<string> PlanOfAsync(Func<(string Text, (string Name, object? Value)[] Parameters), bool> predicate)
    {
        var sent = factory.Sql.Captured.Where(predicate).ToList();
        Assert.True(sent.Count > 0, "No statement matched. Sent: " + string.Join(" /// ", factory.Sql.Captured.Select(c => c.Text)));
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        var plans = new List<string>();
        foreach (var (text, parameters) in sent)
        {
            await using var command = new NpgsqlCommand("EXPLAIN " + text, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            }

            await using var reader = await command.ExecuteReaderAsync();
            var plan = new List<string>();
            while (await reader.ReadAsync())
            {
                plan.Add(reader.GetString(0));
            }

            plans.Add(string.Join('\n', plan));
        }

        return string.Join("\n----\n", plans);
    }
}
