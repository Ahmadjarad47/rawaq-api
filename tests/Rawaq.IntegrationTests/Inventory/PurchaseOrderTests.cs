using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>S7.17 to S7.20 and the rest of the purchasing: the status machine, the receipt into the ledger, the lists and the reorder suggestions.</summary>
[Collection(ApiCollection.Name)]
public sealed class PurchaseOrderTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetCrmAsync();

    [Fact]
    public async Task S7_17_a_draft_cannot_be_received_a_send_needs_a_supplier_and_a_line_and_receiving_a_sent_order_raises_the_balances()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ", cost: 2m, opening: 10m);
        var b = await StockApi.AddItemAsync(owner, "ب", cost: 3m, opening: 0m);
        var order = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 100m, 2.5m), (b, 40m, 3.5m)), "مورد"));
        var id = order.GetProperty("id").GetGuid();
        var noSupplier = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m)), "  "));
        var noLines = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody([], "مورد"));

        var direct = await StockApi.PoActionAsync(owner, id, "receive", StockApi.Etag(order));
        var emptySupplier = await StockApi.PoActionAsync(owner, noSupplier.GetProperty("id").GetGuid(), "send", StockApi.Etag(noSupplier));
        var emptyLines = await StockApi.PoActionAsync(owner, noLines.GetProperty("id").GetGuid(), "send", StockApi.Etag(noLines));
        var sent = await StockApi.PoActionAsync(owner, id, "send", StockApi.Etag(order));
        var sentBody = await sent.Content.ReadFromJsonAsync<JsonElement>();
        await factory.ExecuteAsync("DELETE FROM crm.activities WHERE kind = 'stock'");
        var received = await StockApi.PoActionAsync(owner, id, "receive", StockApi.EtagOf(sent));
        var receivedBody = await received.Content.ReadFromJsonAsync<JsonElement>();
        var moves = (await StockApi.MovesAsync(owner, $"ref={order.GetProperty("no").GetString()}")).GetProperty("items").EnumerateArray().ToList();
        var again = await StockApi.PoActionAsync(owner, id, "receive", StockApi.EtagOf(received));

        Assert.Equal(HttpStatusCode.Conflict, direct.StatusCode);
        Assert.Equal("PurchaseOrder.InvalidTransition", await IdentityApi.CodeAsync(direct));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, emptySupplier.StatusCode);
        Assert.Equal("PurchaseOrder.SupplierRequired", await IdentityApi.CodeAsync(emptySupplier));
        Assert.Equal("PurchaseOrder.NoLines", await IdentityApi.CodeAsync(emptyLines));
        Assert.Equal("sent", sentBody.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, sentBody.GetProperty("sentAt").ValueKind);
        Assert.Equal("received", receivedBody.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, receivedBody.GetProperty("receivedAt").ValueKind);
        Assert.Equal(110m, await StockApi.QtyAsync(owner, a));
        Assert.Equal(40m, await StockApi.QtyAsync(owner, b));
        // part 23 R10 (owner decision): a receipt sets the cost to the last purchase price
        Assert.Equal(2.5m, (await StockApi.GetItemAsync(owner, a)).GetProperty("cost").GetDecimal());
        Assert.Equal(3.5m, (await StockApi.GetItemAsync(owner, b)).GetProperty("cost").GetDecimal());
        Assert.Equal(2, moves.Count);
        Assert.All(moves, m =>
        {
            Assert.Equal("in", m.GetProperty("kind").GetString());
            Assert.Equal("po-receive", m.GetProperty("source").GetString());
            Assert.Equal(id, m.GetProperty("sourceId").GetGuid());
        });
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stock' AND text LIKE '%استلام أمر الشراء%'"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task S7_18_a_sent_order_cannot_be_deleted_and_a_cancelled_or_draft_one_can()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner);
        var toSend = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m))));
        var toCancel = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m))));
        var draft = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m))));
        var sent = await StockApi.PoActionAsync(owner, toSend.GetProperty("id").GetGuid(), "send", StockApi.Etag(toSend));
        var cancelled = await StockApi.PoActionAsync(owner, toCancel.GetProperty("id").GetGuid(), "cancel", StockApi.Etag(toCancel));

        var deleteSent = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.PurchaseOrders}/{toSend.GetProperty("id").GetGuid()}", StockApi.EtagOf(sent));
        var deleteCancelled = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.PurchaseOrders}/{toCancel.GetProperty("id").GetGuid()}", StockApi.EtagOf(cancelled));
        var deleteDraft = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.PurchaseOrders}/{draft.GetProperty("id").GetGuid()}", StockApi.Etag(draft));
        var receivedId = await StockApi.SeedPoAsync(factory, "PO-0001");
        var received = await StockApi.GetPoAsync(owner, receivedId);
        var deleteReceived = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.PurchaseOrders}/{receivedId}", StockApi.Etag(received));

        Assert.Equal(HttpStatusCode.Conflict, deleteSent.StatusCode);
        Assert.Equal("PurchaseOrder.NotDeletable", await IdentityApi.CodeAsync(deleteSent));
        Assert.Equal(HttpStatusCode.NoContent, deleteCancelled.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleteDraft.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deleteReceived.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM inventory.po_lines WHERE po_id = '{toCancel.GetProperty("id").GetGuid()}'"));
    }

    [Fact]
    public async Task S7_19_the_suggestions_on_the_seed_are_only_the_grey_profile_with_the_quantity_on_order_taken_off_the_others()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var suggestions = await StockApi.SuggestionsAsync(owner);

        var supplier = Assert.Single(suggestions.EnumerateArray());
        Assert.Equal("الخليج للبلاستيك", supplier.GetProperty("supplier").GetString());
        var line = Assert.Single(supplier.GetProperty("lines").EnumerateArray());
        Assert.Equal("بروفايل PVC رمادي", line.GetProperty("itemName").GetString());
        Assert.Equal("متر", line.GetProperty("unit").GetString());
        Assert.Equal(580m, line.GetProperty("qty").GetDecimal()); // 2 x 500 - 420
        Assert.Equal(1.55m, line.GetProperty("unitCost").GetDecimal());
        Assert.Equal("low", line.GetProperty("reason").GetString());
        Assert.Equal(899m, supplier.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task S7_20_applying_the_suggestions_makes_a_draft_per_supplier_and_a_second_apply_is_422()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "purchasing.view");
        using var viewer = factory.ClientFor(viewerId);
        var before = await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'purchase-order' AND year = 0");

        var first = await owner.PostAsJsonAsync($"{StockApi.PurchaseOrders}/suggestions/apply", new { includeBom = false });
        var created = await first.Content.ReadFromJsonAsync<JsonElement>();
        var second = await owner.PostAsJsonAsync($"{StockApi.PurchaseOrders}/suggestions/apply", new { includeBom = false });
        var empty = await StockApi.SuggestionsAsync(owner);
        var denied = await viewer.PostAsJsonAsync($"{StockApi.PurchaseOrders}/suggestions/apply", new { includeBom = false });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var po = Assert.Single(created.EnumerateArray());
        Assert.Equal($"PO-{before + 1:D4}", po.GetProperty("no").GetString());
        Assert.Equal("draft", po.GetProperty("status").GetString());
        Assert.Equal("الخليج للبلاستيك", po.GetProperty("supplier").GetString());
        Assert.Equal(StockApi.Today(), po.GetProperty("date").GetString());
        Assert.Equal(StockApi.DaysFromToday(7), po.GetProperty("expectedDate").GetString());
        Assert.Equal(899m, po.GetProperty("total").GetDecimal());
        var lines = po.GetProperty("lines").EnumerateArray().Single();
        Assert.Equal(580m, lines.GetProperty("qty").GetDecimal());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal("PurchaseOrder.NothingToSuggest", await IdentityApi.CodeAsync(second));
        Assert.Equal(0, empty.GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task With_the_bom_demand_the_larger_of_the_two_needs_wins_per_item_and_the_lines_are_grouped_by_supplier_including_the_empty_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        const string expectedSql = """
            WITH demand AS (
                SELECT bl.stock_item_id AS item_id, sum(oi.qty * bl.qty_per_door * (1 + bl.waste_pct / 100.0) * CASE
                    WHEN bl.color IS NULL THEN 1
                    WHEN oi.color IS NULL THEN 1.0 / greatest((SELECT count(*) FROM catalog.product_colors c WHERE c.product_id = bl.product_id), 1)
                    WHEN bl.color = oi.color THEN 1 ELSE 0 END) AS required
                FROM sales.order_items oi
                JOIN sales.orders o ON o.id = oi.order_id AND o.status IN ('pending', 'in-progress')
                JOIN catalog.bom_lines bl ON bl.product_id = oi.product_id
                GROUP BY bl.stock_item_id),
            need AS (
                SELECT i.id, i.name, i.supplier,
                       GREATEST(CASE WHEN i.active AND i.qty <= i.min_qty THEN GREATEST(2 * i.min_qty - i.qty, 0) ELSE 0 END, GREATEST(coalesce(d.required, 0) - i.qty, 0)) AS need
                FROM inventory.stock_items i LEFT JOIN demand d ON d.item_id = i.id),
            on_order AS (
                SELECT l.item_id, sum(l.qty) AS qty FROM inventory.po_lines l JOIN inventory.purchase_orders p ON p.id = l.po_id AND p.status IN ('draft', 'sent') GROUP BY l.item_id)
            SELECT n.name || '=' || ceil(n.need - coalesce(o.qty, 0))::text
            FROM need n LEFT JOIN on_order o ON o.item_id = n.id
            WHERE ceil(n.need - coalesce(o.qty, 0)) > 0
            ORDER BY n.name
            """;
        var expected = await ScalarListAsync(expectedSql);

        var suggestions = await StockApi.SuggestionsAsync(owner, includeBom: true);
        var lines = suggestions.EnumerateArray().SelectMany(s => s.GetProperty("lines").EnumerateArray()).ToList();
        var actual = lines.Select(l => $"{l.GetProperty("itemName").GetString()}={l.GetProperty("qty").GetDecimal():0}").OrderBy(s => s, StringComparer.Ordinal).ToList();

        Assert.True(expected.Count > 1);
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual);
        Assert.Contains(lines, l => l.GetProperty("reason").GetString() == "bom");
        var suppliers = suggestions.EnumerateArray().Select(s => s.GetProperty("supplier").GetString()!).ToList();
        Assert.Equal(suppliers.Order(StringComparer.Ordinal), suppliers);
        Assert.Contains("", suppliers);
        Assert.All(suggestions.EnumerateArray(), s => Assert.Equal(
            s.GetProperty("lines").EnumerateArray().Sum(l => Math.Round(l.GetProperty("qty").GetDecimal() * l.GetProperty("unitCost").GetDecimal(), 3, MidpointRounding.AwayFromZero)),
            s.GetProperty("total").GetDecimal()));

        var apply = await owner.PostAsJsonAsync($"{StockApi.PurchaseOrders}/suggestions/apply", new { includeBom = true });
        var created = await apply.Content.ReadFromJsonAsync<JsonElement>();
        var nos = created.EnumerateArray().Select(p => p.GetProperty("no").GetString()!).ToList();
        Assert.Equal(HttpStatusCode.Created, apply.StatusCode);
        Assert.Equal(suppliers.Count, nos.Count);
        Assert.Equal(nos.Order(StringComparer.Ordinal), nos);
        Assert.Equal(suppliers, created.EnumerateArray().Select(p => p.GetProperty("supplier").GetString()!));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.PostAsJsonAsync($"{StockApi.PurchaseOrders}/suggestions/apply", new { includeBom = true })).StatusCode);
    }

    private async Task<List<string>> ScalarListAsync(string sql)
    {
        await using var connection = new Npgsql.NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var list = new List<string>();
        while (await reader.ReadAsync())
        {
            list.Add(reader.GetString(0));
        }

        return list;
    }

    [Fact]
    public async Task A_new_order_is_a_draft_with_a_number_the_total_and_the_item_names_and_the_validation_applies()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ");
        var b = await StockApi.AddItemAsync(owner, "ب");
        var before = await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'purchase-order' AND year = 0");

        var response = await StockApi.CreatePoAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 300m, 2.9m), (b, 145m, 3.1m)), " ديكور ", notes: " ملاحظة "));
        var order = await response.Content.ReadFromJsonAsync<JsonElement>();
        var noDates = await owner.PostAsJsonAsync(StockApi.PurchaseOrders, new { supplier = "x", lines = Array.Empty<object>() });
        var backwards = await StockApi.CreatePoAsync(owner, StockApi.PoBody([], expectedDate: StockApi.DaysFromToday(-1)));
        var zero = await StockApi.CreatePoAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 0m, 1m))));
        var negativeCost = await StockApi.CreatePoAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, -1m))));
        var duplicate = await StockApi.CreatePoAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m), (a, 2m, 1m))));
        var ghost = await StockApi.CreatePoAsync(owner, StockApi.PoBody(StockApi.PoLines((Guid.NewGuid(), 1m, 1m))));
        var longSupplier = await StockApi.CreatePoAsync(owner, StockApi.PoBody([], new string('s', 121)));
        var emptyOk = await StockApi.CreatePoAsync(owner, StockApi.PoBody([], ""));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/purchase-orders/{order.GetProperty("id").GetGuid()}", response.Headers.Location!.ToString());
        Assert.Equal($"PO-{before + 1:D4}", order.GetProperty("no").GetString());
        Assert.Equal("draft", order.GetProperty("status").GetString());
        Assert.Equal("ديكور", order.GetProperty("supplier").GetString());
        Assert.Equal("ملاحظة", order.GetProperty("notes").GetString());
        Assert.Equal(1319.5m, order.GetProperty("total").GetDecimal());
        Assert.Equal(["أ", "ب"], order.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("itemName").GetString()));
        Assert.Equal([870m, 449.5m], order.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("lineTotal").GetDecimal()));
        Assert.Equal(HttpStatusCode.BadRequest, noDates.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
        Assert.True((await IdentityApi.JsonAsync(backwards)).GetProperty("errors").TryGetProperty("expectedDate", out _));
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negativeCost.StatusCode);
        Assert.Equal("PurchaseOrder.DuplicateItem", await IdentityApi.CodeAsync(duplicate));
        Assert.Equal("PurchaseOrder.ItemNotFound", await IdentityApi.CodeAsync(ghost));
        Assert.Equal(HttpStatusCode.BadRequest, longSupplier.StatusCode);
        Assert.Equal(HttpStatusCode.Created, emptyOk.StatusCode);
    }

    [Fact]
    public async Task A_draft_is_edited_with_if_match_and_a_sent_order_is_not()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ");
        var b = await StockApi.AddItemAsync(owner, "ب");
        var order = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m)), ""));
        var id = order.GetProperty("id").GetGuid();

        var none = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.PurchaseOrders}/{id}", null, StockApi.PoBody([]));
        var edited = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.PurchaseOrders}/{id}", StockApi.Etag(order), StockApi.PoBody(StockApi.PoLines((b, 10m, 2m), (a, 5m, 1m)), "المورد الجديد"));
        var body = await edited.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.PurchaseOrders}/{id}", StockApi.Etag(order), StockApi.PoBody([]));
        var sent = await StockApi.PoActionAsync(owner, id, "send", StockApi.EtagOf(edited));
        var afterSend = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.PurchaseOrders}/{id}", StockApi.EtagOf(sent), StockApi.PoBody([]));

        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal("المورد الجديد", body.GetProperty("supplier").GetString());
        Assert.Equal(["ب", "أ"], body.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("itemName").GetString()));
        Assert.Equal(25m, body.GetProperty("total").GetDecimal());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, afterSend.StatusCode);
        Assert.Equal("PurchaseOrder.NotEditable", await IdentityApi.CodeAsync(afterSend));
    }

    [Fact]
    public async Task Cancelling_works_from_draft_and_sent_and_not_from_received_or_cancelled_and_adds_an_activity_line()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner);
        var draft = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m))));
        var sent = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m))));
        var sentResponse = await StockApi.PoActionAsync(owner, sent.GetProperty("id").GetGuid(), "send", StockApi.Etag(sent));
        await factory.ExecuteAsync("DELETE FROM crm.activities WHERE kind = 'stock'");

        var cancelDraft = await StockApi.PoActionAsync(owner, draft.GetProperty("id").GetGuid(), "cancel", StockApi.Etag(draft));
        var cancelSent = await StockApi.PoActionAsync(owner, sent.GetProperty("id").GetGuid(), "cancel", StockApi.EtagOf(sentResponse));
        var again = await StockApi.PoActionAsync(owner, draft.GetProperty("id").GetGuid(), "cancel", StockApi.EtagOf(cancelDraft));
        var sendCancelled = await StockApi.PoActionAsync(owner, draft.GetProperty("id").GetGuid(), "send", StockApi.EtagOf(cancelDraft));
        var receivedId = await StockApi.SeedPoAsync(factory, "PO-0001");
        var cancelReceived = await StockApi.PoActionAsync(owner, receivedId, "cancel", StockApi.Etag(await StockApi.GetPoAsync(owner, receivedId)));

        Assert.Equal(HttpStatusCode.OK, cancelDraft.StatusCode);
        Assert.Equal("cancelled", (await cancelDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, cancelSent.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, sendCancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancelReceived.StatusCode);
        Assert.Equal("PurchaseOrder.InvalidTransition", await IdentityApi.CodeAsync(cancelReceived));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stock' AND text LIKE '%إلغاء أمر الشراء%'"));
    }

    [Fact]
    public async Task A_stopped_item_still_receives_what_was_bought()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ", opening: 1m);
        var order = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((a, 9m, 1m))));
        var sent = await StockApi.PoActionAsync(owner, order.GetProperty("id").GetGuid(), "send", StockApi.Etag(order));
        await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{a}", StockApi.Etag(await StockApi.GetItemAsync(owner, a)), StockApi.ItemBody("أ", active: false));

        var received = await StockApi.PoActionAsync(owner, order.GetProperty("id").GetGuid(), "receive", StockApi.EtagOf(sent));

        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        Assert.Equal(10m, await StockApi.QtyAsync(owner, a));
    }

    [Fact]
    public async Task The_list_filters_by_status_supplier_and_search_and_the_summary_counts_the_open_orders()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var all = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.PurchaseOrders}?pageSize=200");
        var sent = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.PurchaseOrders}?status=sent");
        var supplier = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.PurchaseOrders}?supplier={Uri.EscapeDataString("ديكور بلس")}");
        var search = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.PurchaseOrders}?q={Uri.EscapeDataString("po-0002")}");
        var bySupplierSearch = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.PurchaseOrders}?q={Uri.EscapeDataString("الخليج")}");
        var summary = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.PurchaseOrders}/summary");

        Assert.Equal(["PO-0003", "PO-0002", "PO-0001"], all.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("no").GetString()));
        Assert.Equal(["PO-0002"], sent.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("no").GetString()));
        Assert.Equal(["PO-0003"], supplier.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("no").GetString()));
        Assert.Equal(["PO-0002"], search.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("no").GetString()));
        Assert.Equal(["PO-0001"], bySupplierSearch.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("no").GetString()));
        var two = all.GetProperty("items")[1];
        Assert.Equal(2, two.GetProperty("lineCount").GetInt32());
        Assert.Equal(1240m, two.GetProperty("total").GetDecimal());
        Assert.Equal(2, summary.GetProperty("openCount").GetInt32());
        Assert.Equal(2559.5m, summary.GetProperty("openValue").GetDecimal());
        Assert.Equal([1, 1, 1, 0], new[] { "draft", "sent", "received", "cancelled" }.Select(k => summary.GetProperty("byStatus").GetProperty(k).GetInt32()));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{StockApi.PurchaseOrders}?status=nope")).StatusCode);
    }

    [Fact]
    public async Task The_detail_has_the_lines_and_the_stamps_of_a_received_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.SeedPoAsync(factory, "PO-0001");

        var order = await StockApi.GetPoAsync(owner, id);

        Assert.Equal("received", order.GetProperty("status").GetString());
        Assert.Equal("الخليج للبلاستيك", order.GetProperty("supplier").GetString());
        Assert.Equal("تم الاستلام كاملاً", order.GetProperty("notes").GetString());
        Assert.Equal(620m, order.GetProperty("total").GetDecimal());
        var line = order.GetProperty("lines").EnumerateArray().Single();
        Assert.Equal("بروفايل PVC رمادي", line.GetProperty("itemName").GetString());
        Assert.Equal(400m, line.GetProperty("qty").GetDecimal());
        Assert.Equal(1.55m, line.GetProperty("unitCost").GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, order.GetProperty("sentAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, order.GetProperty("receivedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, order.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{StockApi.PurchaseOrders}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Sending_needs_approve_receiving_needs_edit_and_a_viewer_can_only_read()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner);
        var editorId = Guid.CreateVersion7();
        var approverId = Guid.CreateVersion7();
        var viewerId = Guid.CreateVersion7();
        foreach (var p in new[] { "purchasing.view", "purchasing.create", "purchasing.edit" })
        {
            factory.Permissions.Grant(editorId, p);
        }

        factory.Permissions.Grant(approverId, "purchasing.approve");
        factory.Permissions.Grant(viewerId, "purchasing.view");
        using var editor = factory.ClientFor(editorId);
        using var approver = factory.ClientFor(approverId);
        using var viewer = factory.ClientFor(viewerId);
        var order = await StockApi.CreatePoOkAsync(editor, StockApi.PoBody(StockApi.PoLines((a, 1m, 1m))));
        var id = order.GetProperty("id").GetGuid();

        var editorSend = await StockApi.PoActionAsync(editor, id, "send", StockApi.Etag(order));
        var approverSend = await StockApi.PoActionAsync(approver, id, "send", StockApi.Etag(order));
        var viewerReceive = await StockApi.PoActionAsync(viewer, id, "receive", StockApi.EtagOf(approverSend));
        var editorReceive = await StockApi.PoActionAsync(editor, id, "receive", StockApi.EtagOf(approverSend));

        Assert.Equal(HttpStatusCode.Forbidden, editorSend.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approverSend.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, viewerReceive.StatusCode);
        Assert.Equal(HttpStatusCode.OK, editorReceive.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(StockApi.PurchaseOrders)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync($"{StockApi.PurchaseOrders}/suggestions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StockApi.CreatePoAsync(viewer, StockApi.PoBody([]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(editor, HttpMethod.Delete, $"{StockApi.PurchaseOrders}/{id}", "\"1\"")).StatusCode);
    }
}
