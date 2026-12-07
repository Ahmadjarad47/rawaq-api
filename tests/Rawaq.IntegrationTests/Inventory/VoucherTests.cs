using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>S7.9, S7.10, S7.13 to S7.15 and the rest of the vouchers: creating, editing, issuing with the shortage check, cancelling with compensating moves, deleting, the order rules and the permissions.</summary>
[Collection(ApiCollection.Name)]
public sealed class VoucherTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetCrmAsync();

    [Fact]
    public async Task S7_9_issuing_a_voucher_without_a_shortage_posts_an_out_move_per_line_lowers_the_balances_and_publishes_the_events()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "vouchers.view");
        factory.Permissions.Grant(viewerId, "stock.view");
        using var viewer = factory.ClientFor(viewerId);
        var a = await StockApi.AddItemAsync(owner, "أ", opening: 100m);
        var b = await StockApi.AddItemAsync(owner, "ب", opening: 50m);
        var orderId = Guid.Parse(await factory.ScalarAsync("SELECT id FROM sales.orders WHERE status IN ('pending', 'in-progress') ORDER BY order_no LIMIT 1"));
        var orderNo = await factory.ScalarAsync($"SELECT order_no FROM sales.orders WHERE id = '{orderId}'");
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 30m), (b, 20m)), orderId));
        var id = voucher.GetProperty("id").GetGuid();
        await factory.ExecuteAsync("TRUNCATE outbox.messages; DELETE FROM crm.activities WHERE kind = 'stock'");
        await using var stream = await SseClient.ConnectAsync(viewer);

        var response = await StockApi.IssueAsync(owner, id, StockApi.Etag(voucher), "مستودع");
        var issued = await response.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();
        var moves = (await StockApi.MovesAsync(owner, $"ref={voucher.GetProperty("no").GetString()}")).GetProperty("items").EnumerateArray().ToList();
        var topics = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            topics.Add((await stream.NextOfTypeAsync("change")).Json.GetProperty("topic").GetString()!);
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("issued", issued.GetProperty("status").GetString());
        Assert.Equal("مستودع", issued.GetProperty("issuedBy").GetString());
        Assert.NotEqual(JsonValueKind.Null, issued.GetProperty("issuedAt").ValueKind);
        Assert.Equal(StockApi.EtagOf(response), StockApi.Etag(issued));
        Assert.Equal(70m, await StockApi.QtyAsync(owner, a));
        Assert.Equal(30m, await StockApi.QtyAsync(owner, b));
        Assert.Equal(2, moves.Count);
        Assert.All(moves, m =>
        {
            Assert.Equal("out", m.GetProperty("kind").GetString());
            Assert.Equal("voucher-issue", m.GetProperty("source").GetString());
            Assert.Equal(id, m.GetProperty("sourceId").GetGuid());
            Assert.Equal(orderNo, m.GetProperty("note").GetString());
        });
        Assert.Equal([-30m, -20m], moves.OrderBy(m => m.GetProperty("itemName").GetString(), StringComparer.Ordinal).Select(m => m.GetProperty("delta").GetDecimal()));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stock'"));
        Assert.Equal(2, topics.Count(t => t == "stock"));
        Assert.Equal(2, topics.Count(t => t == "stock-moves"));
        Assert.Equal(1, topics.Count(t => t == "vouchers"));
    }

    [Fact]
    public async Task S7_10_a_voucher_line_above_the_balance_is_422_with_the_shortages_and_nothing_changes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "كافٍ", opening: 100m);
        var b = await StockApi.AddItemAsync(owner, "ناقص", opening: 5m);
        var c = await StockApi.AddItemAsync(owner, "فارغ");
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 10m), (b, 8m), (c, 3m))));
        var movesBefore = await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves");

        var response = await StockApi.IssueAsync(owner, voucher.GetProperty("id").GetGuid(), StockApi.Etag(voucher));
        var problem = await IdentityApi.JsonAsync(response);
        var after = await StockApi.GetVoucherAsync(owner, voucher.GetProperty("id").GetGuid());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Voucher.Shortage", problem.GetProperty("code").GetString());
        var shortages = problem.GetProperty("shortages").EnumerateArray().ToList();
        Assert.Equal(["ناقص", "فارغ"], shortages.Select(s => s.GetProperty("itemName").GetString()));
        Assert.Equal([8m, 3m], shortages.Select(s => s.GetProperty("need").GetDecimal()));
        Assert.Equal([5m, 0m], shortages.Select(s => s.GetProperty("have").GetDecimal()));
        Assert.Equal([3m, 3m], shortages.Select(s => s.GetProperty("short").GetDecimal()));
        Assert.Equal(b, shortages[0].GetProperty("itemId").GetGuid());
        Assert.Equal("draft", after.GetProperty("status").GetString());
        Assert.Equal(movesBefore, await factory.CountAsync("SELECT count(*) FROM inventory.stock_moves"));
        Assert.Equal(100m, await StockApi.QtyAsync(owner, a));
    }

    [Fact]
    public async Task S7_13_cancelling_an_issued_voucher_needs_approve_and_posts_the_opposite_moves()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var editorId = Guid.CreateVersion7();
        var approverId = Guid.CreateVersion7();
        foreach (var p in new[] { "vouchers.view", "vouchers.edit" })
        {
            factory.Permissions.Grant(editorId, p);
        }

        foreach (var p in new[] { "vouchers.view", "vouchers.edit", "vouchers.approve" })
        {
            factory.Permissions.Grant(approverId, p);
        }

        using var editor = factory.ClientFor(editorId);
        using var approver = factory.ClientFor(approverId);
        var a = await StockApi.AddItemAsync(owner, "أ", opening: 100m);
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 40m)), issueNow: true));
        var id = voucher.GetProperty("id").GetGuid();
        var etag = StockApi.Etag(voucher);

        var denied = await StockApi.CancelVoucherAsync(editor, id, etag);
        Assert.Equal(60m, await StockApi.QtyAsync(owner, a));
        var cancelled = await StockApi.CancelVoucherAsync(approver, id, etag);
        var body = await cancelled.Content.ReadFromJsonAsync<JsonElement>();
        var moves = (await StockApi.MovesAsync(owner, $"itemId={a}")).GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("cancelled", body.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("issuedAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(100m, await StockApi.QtyAsync(owner, a));
        Assert.Equal(["in", "out", "adjust"], moves.Select(m => m.GetProperty("kind").GetString()));
        Assert.Equal("voucher-cancel", moves[0].GetProperty("source").GetString());
        Assert.Equal("cancel", moves[0].GetProperty("note").GetString());
        Assert.Equal(40m, moves[0].GetProperty("delta").GetDecimal());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stock' AND text LIKE '%إلغاء سند الصرف%'"));
    }

    [Fact]
    public async Task S7_14_cancelling_a_cancelled_voucher_is_409_and_editing_or_deleting_an_issued_one_is_409()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, opening: 100m);
        var issued = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 10m)), issueNow: true));
        var issuedId = issued.GetProperty("id").GetGuid();
        var draft = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 10m))));
        var draftId = draft.GetProperty("id").GetGuid();

        var edit = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{issuedId}", StockApi.Etag(issued), StockApi.VoucherBody(StockApi.Lines((a, 1m))));
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.Vouchers}/{issuedId}", StockApi.Etag(issued));
        var issueAgain = await StockApi.IssueAsync(owner, issuedId, StockApi.Etag(issued));
        var cancelDraft = await StockApi.CancelVoucherAsync(owner, draftId, StockApi.Etag(draft));
        var cancelledDraft = await cancelDraft.Content.ReadFromJsonAsync<JsonElement>();
        var cancelAgain = await StockApi.CancelVoucherAsync(owner, draftId, StockApi.EtagOf(cancelDraft));
        var issueCancelled = await StockApi.IssueAsync(owner, draftId, StockApi.EtagOf(cancelDraft));
        var deleteCancelled = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.Vouchers}/{draftId}", StockApi.EtagOf(cancelDraft));

        Assert.Equal("Voucher.NotDraft", await IdentityApi.CodeAsync(edit));
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Voucher.NotDraft", await IdentityApi.CodeAsync(issueAgain));
        Assert.Equal(HttpStatusCode.OK, cancelDraft.StatusCode);
        Assert.Equal("cancelled", cancelledDraft.GetProperty("status").GetString());
        Assert.Equal(90m, await StockApi.QtyAsync(owner, a)); // a draft cancels with no move
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);
        Assert.Equal("Voucher.AlreadyCancelled", await IdentityApi.CodeAsync(cancelAgain));
        Assert.Equal("Voucher.NotDraft", await IdentityApi.CodeAsync(issueCancelled));
        Assert.Equal("Voucher.NotDraft", await IdentityApi.CodeAsync(deleteCancelled));
    }

    [Fact]
    public async Task S7_15_creating_with_issue_now_and_a_shortage_is_422_and_nothing_is_saved_and_no_number_is_used()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, opening: 5m);
        var before = await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'voucher' AND year = 0");
        var vouchersBefore = await factory.CountAsync("SELECT count(*) FROM inventory.vouchers");

        var refused = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 50m)), issueNow: true));
        var next = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m)), issueNow: true));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("Voucher.Shortage", await IdentityApi.CodeAsync(refused));
        Assert.Equal($"ISS-{before + 1:D4}", next.GetProperty("no").GetString());
        Assert.Equal(vouchersBefore + 1, await factory.CountAsync("SELECT count(*) FROM inventory.vouchers"));
        Assert.Equal("issued", next.GetProperty("status").GetString());
        Assert.Equal(4m, await StockApi.QtyAsync(owner, a));
    }

    [Fact]
    public async Task Issue_now_needs_the_edit_permission_as_well_and_a_plain_create_needs_only_create()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, opening: 10m);
        var creatorId = Guid.CreateVersion7();
        factory.Permissions.Grant(creatorId, "vouchers.create");
        using var creator = factory.ClientFor(creatorId);

        var plain = await StockApi.CreateVoucherAsync(creator, StockApi.VoucherBody(StockApi.Lines((a, 1m))));
        var now = await StockApi.CreateVoucherAsync(creator, StockApi.VoucherBody(StockApi.Lines((a, 1m)), issueNow: true));

        Assert.Equal(HttpStatusCode.Created, plain.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, now.StatusCode);
        Assert.Equal(10m, await StockApi.QtyAsync(owner, a));
    }

    [Fact]
    public async Task A_new_voucher_is_a_draft_with_a_number_merged_lines_and_the_item_costs()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ", cost: 2m, opening: 100m);
        var b = await StockApi.AddItemAsync(owner, "ب", cost: 0.5m, opening: 100m);
        var counter = await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'voucher' AND year = 0");

        var response = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 2m), (b, 4m), (a, 3m)), date: StockApi.DaysFromToday(-1), note: " ملاحظة "));
        var voucher = await response.Content.ReadFromJsonAsync<JsonElement>();
        var lines = voucher.GetProperty("lines").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/vouchers/{voucher.GetProperty("id").GetGuid()}", response.Headers.Location!.ToString());
        Assert.Equal($"ISS-{counter + 1:D4}", voucher.GetProperty("no").GetString());
        Assert.Equal("draft", voucher.GetProperty("status").GetString());
        Assert.Equal("ملاحظة", voucher.GetProperty("note").GetString());
        Assert.Equal(StockApi.DaysFromToday(-1), voucher.GetProperty("date").GetString());
        Assert.Equal(2, lines.Count);
        Assert.Equal([5m, 4m], lines.Select(l => l.GetProperty("qty").GetDecimal()));
        Assert.Equal([10m, 2m], lines.Select(l => l.GetProperty("value").GetDecimal()));
        Assert.Equal(9m, voucher.GetProperty("qty").GetDecimal());
        Assert.Equal(12m, voucher.GetProperty("value").GetDecimal());
        Assert.Equal("أ", lines[0].GetProperty("itemName").GetString());
        Assert.Equal(2m, lines[0].GetProperty("cost").GetDecimal());
        Assert.Equal(JsonValueKind.Null, voucher.GetProperty("issuedAt").ValueKind);
        Assert.Equal(100m, await StockApi.QtyAsync(owner, a));
    }

    [Fact]
    public async Task The_voucher_validation_a_line_is_required_with_an_item_and_a_quantity_above_zero_and_the_items_must_exist_and_be_active()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, opening: 10m);
        var stopped = await StockApi.AddItemAsync(owner, "موقوف", opening: 10m, active: false);

        var none = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody([]));
        var zero = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 0m))));
        var ghost = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((Guid.NewGuid(), 1m))));
        var inactive = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((stopped, 1m))));
        var noDate = await owner.PostAsJsonAsync(StockApi.Vouchers, new { lines = StockApi.Lines((a, 1m)) });
        var longNote = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m)), note: new string('n', 201)));

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.True((await IdentityApi.JsonAsync(zero)).GetProperty("errors").TryGetProperty("lines[0].qty", out _));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ghost.StatusCode);
        Assert.Equal("Voucher.ItemNotFound", await IdentityApi.CodeAsync(ghost));
        Assert.Equal("StockItem.Inactive", await IdentityApi.CodeAsync(inactive));
        Assert.Equal(HttpStatusCode.BadRequest, noDate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longNote.StatusCode);
    }

    [Fact]
    public async Task The_linked_order_must_be_pending_or_in_progress_when_the_voucher_is_created_or_its_order_changes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, opening: 10m);
        var active = Guid.Parse(await factory.ScalarAsync("SELECT id FROM sales.orders WHERE status = 'in-progress' ORDER BY order_no LIMIT 1"));
        var completed = Guid.Parse(await factory.ScalarAsync("SELECT id FROM sales.orders WHERE status = 'completed' ORDER BY order_no LIMIT 1"));

        var onCompleted = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m)), completed));
        var onMissing = await StockApi.CreateVoucherAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m)), Guid.NewGuid()));
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m)), active));
        var moved = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{voucher.GetProperty("id").GetGuid()}", StockApi.Etag(voucher), StockApi.VoucherBody(StockApi.Lines((a, 2m)), completed));
        var kept = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{voucher.GetProperty("id").GetGuid()}", StockApi.Etag(voucher), StockApi.VoucherBody(StockApi.Lines((a, 3m)), active));
        await factory.ExecuteAsync($"UPDATE sales.orders SET status = 'completed', stage = 5 WHERE id = '{active}'"); // the order moves on after the voucher was made
        var stillKept = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{voucher.GetProperty("id").GetGuid()}", StockApi.EtagOf(kept), StockApi.VoucherBody(StockApi.Lines((a, 4m)), active));

        Assert.Equal("Voucher.OrderNotActive", await IdentityApi.CodeAsync(onCompleted));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, onCompleted.StatusCode);
        Assert.Equal("Voucher.OrderNotFound", await IdentityApi.CodeAsync(onMissing));
        Assert.Equal("Voucher.OrderNotActive", await IdentityApi.CodeAsync(moved));
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stillKept.StatusCode);
    }

    [Fact]
    public async Task A_draft_is_edited_with_if_match_replacing_the_lines_and_a_stopped_item_may_stay_but_not_be_added()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, "أ", opening: 100m);
        var b = await StockApi.AddItemAsync(owner, "ب", opening: 100m);
        var c = await StockApi.AddItemAsync(owner, "ج", opening: 100m);
        var d = await StockApi.AddItemAsync(owner, "د", opening: 100m, active: false);
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m), (b, 2m))));
        var id = voucher.GetProperty("id").GetGuid();
        await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Stock}/{b}", StockApi.Etag(await StockApi.GetItemAsync(owner, b)), StockApi.ItemBody("ب", active: false));

        var none = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{id}", null, StockApi.VoucherBody(StockApi.Lines((a, 5m))));
        var adding = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{id}", StockApi.Etag(voucher), StockApi.VoucherBody(StockApi.Lines((a, 5m), (d, 2m))));
        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{id}", StockApi.Etag(voucher), StockApi.VoucherBody(StockApi.Lines((b, 7m), (c, 3m), (b, 1m)), note: "جديد"));
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{StockApi.Vouchers}/{id}", StockApi.Etag(voucher), StockApi.VoucherBody(StockApi.Lines((a, 1m))));
        var issue = await StockApi.IssueAsync(owner, id, StockApi.EtagOf(response));

        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, adding.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["ب", "ج"], updated.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("itemName").GetString()));
        Assert.Equal([8m, 3m], updated.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("qty").GetDecimal()));
        Assert.Equal("جديد", updated.GetProperty("note").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("StockItem.Inactive", await IdentityApi.CodeAsync(issue)); // a stopped item takes no more issues
    }

    [Fact]
    public async Task A_draft_is_deleted_with_its_lines_and_a_missing_voucher_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var a = await StockApi.AddItemAsync(owner, opening: 10m);
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((a, 1m))));
        var id = voucher.GetProperty("id").GetGuid();

        var none = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.Vouchers}/{id}", null);
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.Vouchers}/{id}", StockApi.Etag(voucher));
        var again = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{StockApi.Vouchers}/{id}", StockApi.Etag(voucher));

        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM inventory.voucher_lines WHERE voucher_id = '{id}'"));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{StockApi.Vouchers}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{StockApi.Vouchers}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task The_list_filters_by_status_order_and_search_and_gives_the_line_count_quantity_and_value()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var all = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?pageSize=200");
        var drafts = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?status=draft");
        var issued = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?status=issued");
        var byNo = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?q=iss-0008");
        var orderNo = await factory.ScalarAsync("SELECT o.order_no FROM inventory.vouchers v JOIN sales.orders o ON o.id = v.order_id WHERE v.no = 'ISS-0008'");
        var byOrderNo = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?q={Uri.EscapeDataString(orderNo.ToLowerInvariant())}");
        var orderId = Guid.Parse(await factory.ScalarAsync("SELECT order_id FROM inventory.vouchers WHERE no = 'ISS-0008'"));
        var byOrder = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?orderId={orderId}");
        var recent = await owner.GetFromJsonAsync<JsonElement>($"{StockApi.Vouchers}?from={StockApi.DaysFromToday(-3)}&to={StockApi.DaysFromToday(0)}");

        Assert.Equal(3, all.GetProperty("total").GetInt32());
        Assert.Equal(["ISS-0009", "ISS-0008", "ISS-0007"], all.GetProperty("items").EnumerateArray().Select(v => v.GetProperty("no").GetString()));
        Assert.Equal(1, drafts.GetProperty("total").GetInt32());
        Assert.Equal(2, issued.GetProperty("total").GetInt32());
        var eight = byNo.GetProperty("items").EnumerateArray().Single();
        Assert.Equal("ISS-0008", eight.GetProperty("no").GetString());
        Assert.Equal(orderNo, eight.GetProperty("orderNo").GetString());
        Assert.Equal(2, eight.GetProperty("lineCount").GetInt32());
        Assert.Equal(240m, eight.GetProperty("qty").GetDecimal());
        Assert.Equal(296m, eight.GetProperty("value").GetDecimal()); // 80 x 2.4 + 160 x 0.65
        Assert.Equal("مستودع", eight.GetProperty("issuedBy").GetString());
        Assert.Equal(1, byOrderNo.GetProperty("total").GetInt32());
        Assert.Equal(1, byOrder.GetProperty("total").GetInt32());
        Assert.Equal(2, recent.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{StockApi.Vouchers}?status=nope")).StatusCode);
    }

    [Fact]
    public async Task The_detail_has_the_lines_with_item_names_and_the_order_number_and_an_order_with_a_voucher_cannot_be_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = await StockApi.SeedVoucherAsync(factory, "ISS-0007");

        var voucher = await StockApi.GetVoucherAsync(owner, id);
        var seedOrder = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orders/{voucher.GetProperty("orderId").GetGuid()}");

        // An order of its own with no payment, so the voucher is the only thing that keeps it.
        var products = await Sales.OrdersApi.ProductsAsync(owner);
        var order = await Sales.OrdersApi.CreateSimpleAsync(owner, products);
        var item = await StockApi.AddItemAsync(owner, opening: 10m);
        await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((item, 1m)), Sales.OrdersApi.IdOf(order)));
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/orders/{Sales.OrdersApi.IdOf(order)}", Sales.OrdersApi.Etag(order));
        var problem = await IdentityApi.JsonAsync(delete);

        Assert.Equal("issued", voucher.GetProperty("status").GetString());
        Assert.Equal(seedOrder.GetProperty("no").GetString(), voucher.GetProperty("orderNo").GetString());
        var line = voucher.GetProperty("lines").EnumerateArray().Single();
        Assert.Equal("فيلم تكسية جوزي", line.GetProperty("itemName").GetString());
        Assert.Equal(120m, line.GetProperty("qty").GetDecimal());
        Assert.Equal(2.9m, line.GetProperty("cost").GetDecimal());
        Assert.Equal(348m, line.GetProperty("value").GetDecimal());
        Assert.Equal("مستودع", voucher.GetProperty("issuedBy").GetString());
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "vouchers");
    }

    [Fact]
    public async Task The_voucher_permissions_are_separate_and_the_factory_role_issues_but_cannot_cancel_an_issued_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var factoryUser = await factory.SignedInClientAsync("khaled@rawaq.example");
        var a = await StockApi.AddItemAsync(owner, opening: 100m);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "vouchers.view");
        using var viewer = factory.ClientFor(viewerId);

        var created = await StockApi.CreateVoucherOkAsync(factoryUser, StockApi.VoucherBody(StockApi.Lines((a, 5m))));
        var issued = await StockApi.IssueAsync(factoryUser, created.GetProperty("id").GetGuid(), StockApi.Etag(created));
        var cancel = await StockApi.CancelVoucherAsync(factoryUser, created.GetProperty("id").GetGuid(), StockApi.EtagOf(issued));
        var delete = await IdentityApi.SendAsync(factoryUser, HttpMethod.Delete, $"{StockApi.Vouchers}/{created.GetProperty("id").GetGuid()}", StockApi.EtagOf(issued));

        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(StockApi.Vouchers)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StockApi.CreateVoucherAsync(viewer, StockApi.VoucherBody(StockApi.Lines((a, 1m))))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StockApi.IssueAsync(viewer, created.GetProperty("id").GetGuid(), StockApi.EtagOf(issued))).StatusCode);
    }
}
