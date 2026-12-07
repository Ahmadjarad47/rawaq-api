using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>Spec 08 R7 to R12 and S8.6 to S8.11: the checklist of an order, recording an inspection and the stage it moves the order to in the same transaction, the history and the queue.</summary>
[Collection(ApiCollection.Name)]
public sealed class QualityTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public async Task DisposeAsync()
    {
        await factory.ResetOrdersAsync();
        await factory.ResetMasterDataAsync();
    }

    private static readonly string[] General = ["dim-size", "dim-square", "surf-clean", "fin-color", "hw-hinges", "pack-wrap"];

    private static async Task<string[]> ChecklistAsync(HttpClient client, Guid orderId) =>
        [.. (await OperationsApi.GetAsync(client, $"/api/v1/quality/checklist?orderId={orderId}")).EnumerateArray().Select(i => i.GetProperty("code").GetString()!)];

    [Fact]
    public async Task S8_6_the_checklist_of_a_pvc_order_is_the_general_items_and_the_pvc_ones_and_a_stopped_item_disappears()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (pvc, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        var (wpc, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2, products.Modern);

        var codes = await ChecklistAsync(owner, pvc);
        var list = await OperationsApi.GetAsync(owner, $"/api/v1/quality/checklist?orderId={pvc}");
        var wpcCodes = await ChecklistAsync(owner, wpc);
        var item = await MasterDataApi.LookupAsync(owner, "check-item", "pack-wrap");
        var stopped = await MasterDataApi.UpdateLookupAsync(owner, item, ("active", false));
        var afterStop = await ChecklistAsync(owner, pvc);

        Assert.Equal([.. General, "pvc-seam", "pvc-thick"], codes);
        Assert.All(codes, c => Assert.DoesNotContain("wpc", c, StringComparison.Ordinal));
        var first = list[0];
        Assert.Equal("مطابقة المقاسات (العرض × الارتفاع)", first.GetProperty("ar").GetString());
        Assert.Equal("Dimensions match order (W × H)", first.GetProperty("en").GetString());
        Assert.Equal("dimension", first.GetProperty("category").GetString());
        Assert.Equal([.. General, "wpc-core", "wpc-swell"], wpcCodes);
        Assert.Equal(HttpStatusCode.OK, stopped.StatusCode);
        Assert.DoesNotContain("pack-wrap", afterStop);
        Assert.Equal(codes.Length - 1, afterStop.Length);
    }

    [Fact]
    public async Task The_checklist_of_a_mixed_order_has_both_materials_and_an_unknown_order_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain), OrdersApi.Item(products.Modern, 1, 50m, "black")]));

        var codes = await ChecklistAsync(owner, OrdersApi.IdOf(order));

        Assert.Equal(10, codes.Length);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/quality/checklist?orderId={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/quality/checklist")).StatusCode);
    }

    [Fact]
    public async Task S8_7_an_inspection_without_an_outcome_and_three_failed_checks_is_a_reject_and_the_order_stays_in_quality()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);

        var response = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.Failing(3)));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var inspection = body.GetProperty("inspection");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("reject", inspection.GetProperty("outcome").GetString());
        Assert.Equal(3, inspection.GetProperty("defectsCount").GetInt32());
        Assert.Equal(2, inspection.GetProperty("stageBefore").GetInt32());
        Assert.Equal(2, inspection.GetProperty("stageAfter").GetInt32());
        Assert.Equal(2, body.GetProperty("order").GetProperty("stage").GetInt32());
        Assert.Equal("in-progress", body.GetProperty("order").GetProperty("status").GetString());
        Assert.Equal(2, (await OperationsApi.OrderAsync(owner, id)).GetProperty("stage").GetInt32());
        Assert.Equal(5, inspection.GetProperty("results").GetArrayLength());
        Assert.Equal(3, inspection.GetProperty("results").EnumerateArray().Count(r => !r.GetProperty("pass").GetBoolean()));
        Assert.Equal($"/api/v1/inspections/{OperationsApi.IdOf(inspection)}", response.Headers.Location!.OriginalString);
        Assert.Equal(OperationsApi.Etag(inspection), response.Headers.ETag!.ToString());
    }

    [Fact]
    public async Task S8_8_a_pass_moves_the_order_to_ready_in_the_same_transaction_with_the_events_and_the_activity_lines()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "quality.view");
        factory.Permissions.Grant(viewerId, "orders.view");
        using var viewer = factory.ClientFor(viewerId);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, no) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        await factory.ExecuteAsync("TRUNCATE outbox.messages; DELETE FROM crm.activities WHERE kind IN ('quality', 'stage')");
        await using var stream = await SseClient.ConnectAsync(viewer);

        var response = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();
        var topics = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            topics.Add((await stream.NextOfTypeAsync("change")).Json.GetProperty("topic").GetString()!);
        }

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("pass", body.GetProperty("inspection").GetProperty("outcome").GetString());
        Assert.Equal(3, body.GetProperty("inspection").GetProperty("stageAfter").GetInt32());
        Assert.Equal(3, body.GetProperty("order").GetProperty("stage").GetInt32());
        var order = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal(3, order.GetProperty("stage").GetInt32());
        Assert.Equal(order.GetProperty("version").GetUInt32(), body.GetProperty("order").GetProperty("version").GetUInt32());
        Assert.Contains("inspections", topics);
        Assert.Contains("orders", topics);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'quality' AND ref = '{no}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'stage' AND ref = '{no}'"));
    }

    [Fact]
    public async Task S8_9_a_rework_sends_the_order_back_to_production_and_it_stays_in_progress()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);

        var response = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.Failing(1)));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("rework", body.GetProperty("inspection").GetProperty("outcome").GetString());
        Assert.Equal(1, body.GetProperty("inspection").GetProperty("stageAfter").GetInt32());
        Assert.Equal(1, body.GetProperty("order").GetProperty("stage").GetInt32());
        Assert.Equal("in-progress", body.GetProperty("order").GetProperty("status").GetString());
        Assert.Equal("in-progress", (await OperationsApi.OrderAsync(owner, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task An_outcome_the_client_chose_wins_over_the_suggestion()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);

        var response = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.Failing(2), outcome: "pass"));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("pass", body.GetProperty("inspection").GetProperty("outcome").GetString());
        Assert.Equal(2, body.GetProperty("inspection").GetProperty("defectsCount").GetInt32());
        Assert.Equal(3, body.GetProperty("order").GetProperty("stage").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task S8_10_an_inspection_of_an_order_that_is_not_at_the_quality_stage_is_a_409_and_nothing_is_saved(int stage)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, stage);
        var before = await factory.CountAsync("SELECT count(*) FROM operations.inspections");
        await factory.ExecuteAsync("TRUNCATE outbox.messages");

        var response = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Inspection.OrderNotInQuality", await OperationsApi.CodeOf(response));
        Assert.Equal(before, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
        Assert.Equal(stage, (await OperationsApi.OrderAsync(owner, id)).GetProperty("stage").GetInt32());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
    }

    [Fact]
    public async Task S8_11_when_the_order_cannot_move_nothing_is_saved_no_inspection_no_event_no_activity()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        var order = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal(HttpStatusCode.OK, (await OrdersApi.CancelAsync(owner, id, OrdersApi.Etag(order))).StatusCode);
        var before = await factory.CountAsync("SELECT count(*) FROM operations.inspections");
        await factory.ExecuteAsync("TRUNCATE outbox.messages; DELETE FROM crm.activities WHERE kind IN ('quality', 'stage')");

        var response = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind IN ('quality', 'stage')"));
        Assert.Equal("cancelled", (await OperationsApi.OrderAsync(owner, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_results_are_checked_one_error_code_each_and_nothing_is_saved_or_moved()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        var before = await factory.CountAsync("SELECT count(*) FROM operations.inspections");

        var none = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, []));
        var unknown = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, [("dim-size", true), ("no-such-item", false)]));
        var wrongKind = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, [("dimension", true)]));
        var duplicate = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, [("dim-size", true), ("dim-size", false)]));
        var noInspector = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass, inspector: " "));
        var future = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass, date: OrdersApi.DaysFromToday(3)));
        var badOutcome = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass, outcome: "maybe"));
        var longNotes = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass, notes: new string('ن', 501)));
        var noOrder = await OperationsApi.RecordAsync(owner, new { inspector = "x", results = new[] { new { itemCode = "dim-size", pass = true } } });
        var missingOrder = await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(Guid.NewGuid(), OperationsApi.AllPass));

        Assert.Equal("Inspection.NoResults", await OperationsApi.CodeOf(none));
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal("Inspection.UnknownItem", await OperationsApi.CodeOf(unknown));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal("Inspection.UnknownItem", await OperationsApi.CodeOf(wrongKind));
        Assert.Equal("Inspection.DuplicateItem", await OperationsApi.CodeOf(duplicate));
        Assert.Equal("Inspection.InspectorInvalid", await OperationsApi.CodeOf(noInspector));
        Assert.Equal("Inspection.DateInvalid", await OperationsApi.CodeOf(future));
        Assert.Equal(HttpStatusCode.BadRequest, badOutcome.StatusCode);
        Assert.Equal("Inspection.NotesInvalid", await OperationsApi.CodeOf(longNotes));
        Assert.Equal(HttpStatusCode.BadRequest, noOrder.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingOrder.StatusCode);
        Assert.Equal("Inspection.OrderNotFound", await OperationsApi.CodeOf(missingOrder));
        Assert.Equal(before, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
        Assert.Equal(2, (await OperationsApi.OrderAsync(owner, id)).GetProperty("stage").GetInt32());
    }

    [Fact]
    public async Task An_inspection_is_immutable_there_is_no_edit_or_delete()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var inspection = (await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?pageSize=1")).GetProperty("items")[0];
        var url = $"{OperationsApi.Inspections}/{OperationsApi.IdOf(inspection)}";

        var put = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(inspection), new { inspector = "x" });
        var patch = await IdentityApi.SendAsync(owner, HttpMethod.Patch, url, OperationsApi.Etag(inspection), new { inspector = "x" });
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, OperationsApi.Etag(inspection));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, put.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, patch.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, delete.StatusCode);
        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM operations.inspections"));
    }

    [Fact]
    public async Task Two_inspections_of_the_same_order_at_once_one_wins_and_the_other_sees_the_new_stage()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);

        var results = await Task.WhenAll(
            OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass)),
            OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.AllPass)));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.inspections WHERE order_id = '{id}'"));
        Assert.Equal(3, (await OperationsApi.OrderAsync(owner, id)).GetProperty("stage").GetInt32());
    }

    [Fact]
    public async Task The_quality_queue_lists_the_active_orders_at_stage_2_by_due_date_with_their_rejects()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, no) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        var before = await OperationsApi.GetAsync(owner, "/api/v1/quality/queue");
        await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.Failing(4)));
        await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.Failing(5)));

        var after = await OperationsApi.GetAsync(owner, "/api/v1/quality/queue");

        var expected = await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE status IN ('pending','in-progress') AND stage = 2");
        Assert.Equal(expected, after.GetArrayLength());
        Assert.Equal(expected, before.GetArrayLength());
        var row = after.EnumerateArray().Single(r => r.GetProperty("orderId").GetGuid() == id);
        Assert.Equal(no, row.GetProperty("orderNo").GetString());
        Assert.Equal(2, row.GetProperty("rejects").GetInt32());
        Assert.Equal(2, row.GetProperty("doors").GetInt32());
        Assert.False(string.IsNullOrEmpty(row.GetProperty("customerName").GetString()));
        var due = after.EnumerateArray().Select(r => r.GetProperty("dueDate").GetString()!).ToList();
        Assert.Equal(due.Order(StringComparer.Ordinal), due);
        Assert.Equal(0, before.EnumerateArray().Single(r => r.GetProperty("orderId").GetGuid() == id).GetProperty("rejects").GetInt32());
    }

    [Fact]
    public async Task The_history_filters_by_order_outcome_and_dates_newest_first_and_the_detail_has_the_labels()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var all = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?pageSize=200");
        var rejects = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?outcome=reject");
        var reworks = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?outcome=rework");
        var recent = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?from={OrdersApi.DaysFromToday(-5)}&to={OrdersApi.Today()}");
        var page = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?page=2&pageSize=5");
        var bad = await owner.GetAsync($"{OperationsApi.Inspections}?outcome=bogus");
        var backwards = await owner.GetAsync($"{OperationsApi.Inspections}?from={OrdersApi.Today()}&to={OrdersApi.DaysFromToday(-3)}");

        var dates = all.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("date").GetString()!).ToList();
        Assert.Equal(12, all.GetProperty("total").GetInt32());
        Assert.Equal(dates.OrderDescending(StringComparer.Ordinal), dates);
        Assert.Equal(1, rejects.GetProperty("total").GetInt32());
        Assert.Equal(3, rejects.GetProperty("items")[0].GetProperty("defectsCount").GetInt32());
        Assert.Equal(3, reworks.GetProperty("total").GetInt32());
        Assert.Equal(await factory.CountAsync($"SELECT count(*) FROM operations.inspections WHERE inspection_date BETWEEN current_date - 5 AND current_date"), recent.GetProperty("total").GetInt32());
        Assert.Equal(5, page.GetProperty("items").GetArrayLength());
        Assert.Equal(2, page.GetProperty("page").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);

        var order = rejects.GetProperty("items")[0].GetProperty("orderId").GetGuid();
        var ofOrder = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?orderId={order}");
        Assert.Equal(2, ofOrder.GetProperty("total").GetInt32());
        Assert.All(ofOrder.GetProperty("items").EnumerateArray(), i => Assert.Equal(order, i.GetProperty("orderId").GetGuid()));

        var detail = await owner.GetAsync($"{OperationsApi.Inspections}/{OperationsApi.IdOf(rejects.GetProperty("items")[0])}");
        var body = await detail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(OperationsApi.Etag(body), detail.Headers.ETag!.ToString());
        var failed = body.GetProperty("results").EnumerateArray().Where(r => !r.GetProperty("pass").GetBoolean()).Select(r => r.GetProperty("itemCode").GetString()).Order().ToList();
        Assert.Equal(["dim-size", "dim-square", "hw-hinges"], failed);
        Assert.All(body.GetProperty("results").EnumerateArray(), r =>
        {
            Assert.False(string.IsNullOrEmpty(r.GetProperty("ar").GetString()));
            Assert.False(string.IsNullOrEmpty(r.GetProperty("en").GetString()));
        });
        Assert.Equal("مقاس خاطئ — إعادة قص", body.GetProperty("notes").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{OperationsApi.Inspections}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task The_history_with_include_results_gives_each_row_the_results_of_the_detail_in_a_constant_number_of_queries()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var cache = factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>();

        async Task<(JsonElement Page, long Queries)> Measure(string query)
        {
            await cache.RemoveByTagAsync(["inspections"]);
            var before = factory.Sql.Count;
            var response = await owner.GetAsync($"{OperationsApi.Inspections}?{query}");
            var queries = factory.Sql.Count - before;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>(), queries);
        }

        await Measure("pageSize=200&include=results"); // warms the session and the master data cache, which the counts below must not include
        var (withResults, many) = await Measure("pageSize=200&include=results");
        var (small, few) = await Measure("pageSize=2&include=results");
        var (plain, withoutInclude) = await Measure("pageSize=200");

        Assert.Equal(12, withResults.GetProperty("items").GetArrayLength());
        foreach (var row in withResults.GetProperty("items").EnumerateArray())
        {
            var detail = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}/{OperationsApi.IdOf(row)}");
            Assert.Equal(detail.GetProperty("results").GetRawText(), row.GetProperty("results").GetRawText());
        }

        Assert.Equal(many, few);
        Assert.Equal(withoutInclude + 1, many);
        Assert.Equal(2, small.GetProperty("items").GetArrayLength());
        Assert.All(plain.GetProperty("items").EnumerateArray(), r => Assert.Equal(JsonValueKind.Null, r.GetProperty("results").ValueKind));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{OperationsApi.Inspections}?include=items")).StatusCode);
    }

    [Fact]
    public async Task A_stopped_check_item_keeps_its_label_on_old_inspections_and_a_used_one_cannot_be_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var inspection = (await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}?outcome=reject")).GetProperty("items")[0];
        var item = await MasterDataApi.LookupAsync(owner, "check-item", "dim-size");
        await MasterDataApi.UpdateLookupAsync(owner, item, ("active", false));

        var detail = await OperationsApi.GetAsync(owner, $"{OperationsApi.Inspections}/{OperationsApi.IdOf(inspection)}");
        var stoppedItem = await MasterDataApi.LookupAsync(owner, "check-item", "dim-size");
        var delete = await MasterDataApi.DeleteLookupAsync(owner, stoppedItem);
        var problem = await delete.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("مطابقة المقاسات (العرض × الارتفاع)", detail.GetProperty("results").EnumerateArray().Single(r => r.GetProperty("itemCode").GetString() == "dim-size").GetProperty("ar").GetString());
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        var usage = problem.GetProperty("usage").EnumerateArray().Single(u => u.GetProperty("source").GetString() == "inspections");
        Assert.True(usage.GetProperty("n").GetInt32() >= 1);
    }

    [Fact]
    public async Task An_order_with_an_inspection_cannot_be_deleted_and_the_usage_says_so()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        await OperationsApi.RecordAsync(owner, OperationsApi.InspectionBody(id, OperationsApi.Failing(3)));
        var order = await OperationsApi.OrderAsync(owner, id);

        var response = await OrdersApi.DeleteAsync(owner, id, OrdersApi.Etag(order));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Order.InUse", problem.GetProperty("code").GetString());
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "inspections" && u.GetProperty("n").GetInt32() == 1);
    }

    [Fact]
    public async Task The_quality_endpoints_need_the_quality_permissions()
    {
        var viewer = Guid.CreateVersion7();
        var inspector = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "quality.view");
        factory.Permissions.Grant(inspector, "quality.view");
        factory.Permissions.Grant(inspector, "quality.create");
        using var viewerClient = factory.ClientFor(viewer);
        using var inspectorClient = factory.ClientFor(inspector);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);

        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/api/v1/quality/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync($"/api/v1/quality/checklist?orderId={id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync(OperationsApi.Inspections)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.PostAsJsonAsync(OperationsApi.Inspections, OperationsApi.InspectionBody(id, OperationsApi.AllPass))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await inspectorClient.PostAsJsonAsync(OperationsApi.Inspections, OperationsApi.InspectionBody(id, OperationsApi.AllPass))).StatusCode);
    }
}
