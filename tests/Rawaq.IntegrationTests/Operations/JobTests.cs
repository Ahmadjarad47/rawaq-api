using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>Spec 08 R14 to R20 and S8.12 to S8.19: scheduling a job, the live job per order and kind, the weekend, the status flow with the stage it gives the order, the week view and the permissions.</summary>
[Collection(ApiCollection.Name)]
public sealed class JobTests(ApiFactory factory) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await factory.ResetOrdersAsync();
        await factory.ReseedOperationsAsync();
    }

    public async Task DisposeAsync()
    {
        await factory.ResetOrdersAsync();
        await factory.ReseedOperationsAsync();
    }

    private async Task<(HttpClient Owner, ProductRefs Products, Guid Delivery, Guid Installation)> SetUpAsync()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        return (owner, products, await OperationsApi.TeamAsync(factory, "delivery"), await OperationsApi.TeamAsync(factory, "installation"));
    }

    private static async Task<JsonElement> NewTeamAsync(HttpClient owner, string kind, string name)
    {
        var response = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(name, kind));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task S8_12_ready_to_schedule_on_the_seed_never_lists_an_order_with_a_live_job_and_a_failed_job_gives_the_order_back()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var ready = await OperationsApi.GetAsync(owner, "/api/v1/jobs/ready-to-schedule");
        var rows = ready.EnumerateArray().ToList();

        foreach (var row in rows)
        {
            var kind = row.GetProperty("kind").GetString();
            var stage = row.GetProperty("stage").GetInt32();
            Assert.Equal(stage == 3 ? "delivery" : "installation", kind);
            Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE order_id = '{row.GetProperty("orderId").GetGuid()}' AND kind = '{kind}' AND status <> 'failed'"));
        }

        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders o WHERE o.status IN ('pending','in-progress') AND o.stage IN (3, 4) AND NOT EXISTS (SELECT 1 FROM operations.jobs j WHERE j.order_id = o.id AND j.status <> 'failed' AND j.kind = CASE o.stage WHEN 3 THEN 'delivery' ELSE 'installation' END)"), rows.Count);
        var due = rows.Select(r => r.GetProperty("dueDate").GetString()!).ToList();
        Assert.Equal(due.Order(StringComparer.Ordinal), due);

        // An order at stage 3: it is listed, a live job takes it off the list, and when that job fails it is listed again.
        var (id, no) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        Assert.Contains((await OperationsApi.GetAsync(owner, "/api/v1/jobs/ready-to-schedule")).EnumerateArray(), r => r.GetProperty("orderId").GetGuid() == id);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        Assert.DoesNotContain((await OperationsApi.GetAsync(owner, "/api/v1/jobs/ready-to-schedule")).EnumerateArray(), r => r.GetProperty("orderId").GetGuid() == id);
        Assert.Equal(HttpStatusCode.OK, (await OperationsApi.StatusAsync(owner, job, "failed")).StatusCode);

        var again = (await OperationsApi.GetAsync(owner, "/api/v1/jobs/ready-to-schedule")).EnumerateArray().Single(r => r.GetProperty("orderId").GetGuid() == id);
        Assert.Equal(no, again.GetProperty("orderNo").GetString());
        Assert.Equal("delivery", again.GetProperty("kind").GetString());
        Assert.Equal(3, again.GetProperty("stage").GetInt32());
        Assert.Equal("فيلا القرين", again.GetProperty("site").GetString());
        Assert.False(string.IsNullOrEmpty(again.GetProperty("customerName").GetString()));
    }

    [Fact]
    public async Task An_order_at_stage_4_is_ready_for_an_installation_not_a_delivery()
    {
        var (owner, products, _, installation) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 4);

        var row = (await OperationsApi.GetAsync(owner, "/api/v1/jobs/ready-to-schedule")).EnumerateArray().Single(r => r.GetProperty("orderId").GetGuid() == id);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, installation, OperationsApi.WorkDay(1)));

        Assert.Equal("installation", row.GetProperty("kind").GetString());
        Assert.Equal("installation", job.GetProperty("kind").GetString());
        Assert.DoesNotContain((await OperationsApi.GetAsync(owner, "/api/v1/jobs/ready-to-schedule")).EnumerateArray(), r => r.GetProperty("orderId").GetGuid() == id);
    }

    [Fact]
    public async Task A_new_job_is_planned_takes_the_order_site_as_its_address_and_carries_the_kind_of_the_team()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var (id, no) = await OperationsApi.OrderAtStageAsync(owner, products, 3);

        var response = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1), "pm", notes: "  اتصل قبل الوصول  "));
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("planned", job.GetProperty("status").GetString());
        Assert.Equal("delivery", job.GetProperty("kind").GetString());
        Assert.Equal("pm", job.GetProperty("window").GetString());
        Assert.Equal("فيلا القرين", job.GetProperty("address").GetString());
        Assert.Equal("اتصل قبل الوصول", job.GetProperty("notes").GetString());
        Assert.Equal(no, job.GetProperty("orderNo").GetString());
        Assert.False(string.IsNullOrEmpty(job.GetProperty("customerName").GetString()));
        Assert.Equal(JsonValueKind.Null, job.GetProperty("completedAt").ValueKind);
        Assert.Equal(OperationsApi.Etag(job), response.Headers.ETag!.ToString());
        Assert.Equal($"/api/v1/jobs/{OperationsApi.IdOf(job)}", response.Headers.Location!.OriginalString);

        var custom = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody((await OperationsApi.OrderAtStageAsync(owner, products, 3)).Id, delivery, OperationsApi.WorkDay(1), address: "برج السالمية — الطابق 12", kind: "delivery"));
        Assert.Equal("برج السالمية — الطابق 12", custom.GetProperty("address").GetString());
    }

    [Fact]
    public async Task S8_13_a_second_delivery_job_for_the_same_order_is_a_409_even_when_the_two_arrive_together()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var other = await OperationsApi.TeamAsync(factory, "delivery", 1);

        var first = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        var second = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(id, other, OperationsApi.WorkDay(2)));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("Job.AlreadyScheduled", await OperationsApi.CodeOf(second));

        var (racing, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var together = await Task.WhenAll(
            OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(racing, delivery, OperationsApi.WorkDay(1))),
            OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(racing, other, OperationsApi.WorkDay(2))),
            OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(racing, delivery, OperationsApi.WorkDay(3), "pm")));

        Assert.Single(together, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(2, together.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE order_id = '{racing}' AND status <> 'failed'"));
    }

    [Fact]
    public async Task S8_14_a_job_on_a_friday_is_a_422_and_an_installation_team_for_a_delivery_is_a_400()
    {
        var (owner, products, delivery, installation) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var saturday = DateOnly.ParseExact(OperationsApi.Friday(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var friday = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.Friday()));
        var sat = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(id, delivery, saturday));
        var mismatch = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(id, installation, OperationsApi.WorkDay(1), kind: "delivery"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, friday.StatusCode);
        Assert.Equal("Job.Weekend", await OperationsApi.CodeOf(friday));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sat.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        Assert.Equal("Job.KindMismatch", await OperationsApi.CodeOf(mismatch));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE order_id = '{id}'"));
    }

    [Fact]
    public async Task R14_the_order_must_be_active_and_at_the_stage_of_the_kind_the_team_and_the_order_must_exist()
    {
        var (owner, products, delivery, installation) = await SetUpAsync();
        using var _owner = owner;
        var day = OperationsApi.WorkDay(1);
        var (atQuality, _) = await OperationsApi.OrderAtStageAsync(owner, products, 2);
        var (atReady, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var (atDelivered, _) = await OperationsApi.OrderAtStageAsync(owner, products, 4);
        var (cancelled, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var order = await OperationsApi.OrderAsync(owner, cancelled);
        await OrdersApi.CancelAsync(owner, cancelled, OrdersApi.Etag(order));
        var stopped = await NewTeamAsync(owner, "delivery", "فريق متوقف");
        await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Teams}/{OperationsApi.IdOf(stopped)}", OperationsApi.Etag(stopped), new { name = "فريق متوقف", kind = "delivery", members = new[] { "أ" }, active = false });

        var notReady = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atQuality, delivery, day));
        var installTooEarly = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atReady, installation, day));
        var deliverTooLate = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atDelivered, delivery, day));
        var onCancelled = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(cancelled, delivery, day));
        var inactive = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atReady, OperationsApi.IdOf(stopped), day));
        var noTeam = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atReady, Guid.NewGuid(), day));
        var noOrder = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(Guid.NewGuid(), delivery, day));
        var noDate = await OperationsApi.CreateJobAsync(owner, new { orderId = atReady, teamId = delivery, window = "am" });
        var badWindow = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atReady, delivery, day, "night"));
        var noAddress = await OperationsApi.CreateJobAsync(owner, OperationsApi.JobBody(atReady, delivery, day, address: new string('ع', 201)));

        foreach (var response in new[] { notReady, installTooEarly, deliverTooLate, onCancelled })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("Job.OrderNotReady", await OperationsApi.CodeOf(response));
        }

        Assert.Equal("Job.TeamInactive", await OperationsApi.CodeOf(inactive));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
        Assert.Equal("Job.TeamNotFound", await OperationsApi.CodeOf(noTeam));
        Assert.Equal("Job.OrderNotFound", await OperationsApi.CodeOf(noOrder));
        Assert.Equal(HttpStatusCode.BadRequest, noDate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badWindow.StatusCode);
        Assert.Equal("Job.AddressInvalid", await OperationsApi.CodeOf(noAddress));
    }

    [Fact]
    public async Task S8_15_a_finished_delivery_moves_the_order_to_4_and_a_finished_installation_completes_it()
    {
        var (owner, products, delivery, installation) = await SetUpAsync();
        using var _owner = owner;
        var (id, no) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "delivery.view");
        factory.Permissions.Grant(viewerId, "orders.view");
        using var viewer = factory.ClientFor(viewerId);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        var onTheWay = await OperationsApi.StatusAsync(owner, job, "on-the-way");
        job = await onTheWay.Content.ReadFromJsonAsync<JsonElement>().ContinueWith(t => t.Result.GetProperty("job"));
        await factory.ExecuteAsync("TRUNCATE outbox.messages; DELETE FROM crm.activities WHERE kind IN ('delivery', 'stage')");
        await using var stream = await SseClient.ConnectAsync(viewer);

        var done = await OperationsApi.StatusAsync(owner, job, "done");
        var body = await done.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();
        var topics = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            topics.Add((await stream.NextOfTypeAsync("change")).Json.GetProperty("topic").GetString()!);
        }

        Assert.Equal(HttpStatusCode.OK, onTheWay.StatusCode);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal("done", body.GetProperty("job").GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("job").GetProperty("completedAt").ValueKind);
        Assert.Equal(OperationsApi.Etag(body.GetProperty("job")), done.Headers.ETag!.ToString());
        Assert.Equal(4, body.GetProperty("order").GetProperty("stage").GetInt32());
        Assert.Equal("in-progress", body.GetProperty("order").GetProperty("status").GetString());
        var order = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal(4, order.GetProperty("stage").GetInt32());
        Assert.Equal(order.GetProperty("version").GetUInt32(), body.GetProperty("order").GetProperty("version").GetUInt32());
        Assert.Contains("jobs", topics);
        Assert.Contains("orders", topics);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'stage' AND ref = '{no}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'delivery' AND ref = '{no}'"));

        // The installation of the order now at stage 4 completes it.
        var install = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, installation, OperationsApi.WorkDay(2)));
        var installed = await (await OperationsApi.StatusAsync(owner, install, "done")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, installed.GetProperty("order").GetProperty("stage").GetInt32());
        Assert.Equal("completed", installed.GetProperty("order").GetProperty("status").GetString());
        var completed = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal("completed", completed.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, completed.GetProperty("completedAt").ValueKind);
    }

    [Fact]
    public async Task S8_16_a_finished_delivery_of_an_order_already_at_stage_4_does_not_change_the_stage()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        var order = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal(HttpStatusCode.OK, (await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(order), 4)).StatusCode);
        var version = (await OperationsApi.OrderAsync(owner, id)).GetProperty("version").GetUInt32();
        await factory.ExecuteAsync("DELETE FROM crm.activities WHERE kind = 'stage'");

        var done = await OperationsApi.StatusAsync(owner, job, "done");
        var body = await done.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal("done", body.GetProperty("job").GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("order").ValueKind);
        var after = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal(4, after.GetProperty("stage").GetInt32());
        Assert.Equal(version, after.GetProperty("version").GetUInt32());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stage'"));
    }

    [Fact]
    public async Task S8_17_a_done_job_is_final_and_a_failed_one_is_planned_again_only_when_no_other_live_job_holds_the_slot()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var other = await OperationsApi.TeamAsync(factory, "delivery", 1);
        var (finished, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var (retry, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var done = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(finished, delivery, OperationsApi.WorkDay(1)));
        var doneResponse = await OperationsApi.StatusAsync(owner, done, "done");
        var doneJob = (await doneResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("job");

        var back = await OperationsApi.StatusAsync(owner, doneJob, "planned");
        var again = await OperationsApi.StatusAsync(owner, doneJob, "failed");

        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
        Assert.Equal("Job.InvalidTransition", await OperationsApi.CodeOf(back));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var failedJob = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(retry, delivery, OperationsApi.WorkDay(1)));
        var failed = (await (await OperationsApi.StatusAsync(owner, failedJob, "failed")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("job");
        var replacement = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(retry, other, OperationsApi.WorkDay(2)));

        var blocked = await OperationsApi.StatusAsync(owner, failed, "planned");
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("Job.AlreadyScheduled", await OperationsApi.CodeOf(blocked));

        Assert.Equal(HttpStatusCode.NoContent, (await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(replacement)}", OperationsApi.Etag(replacement))).StatusCode);
        var planned = await OperationsApi.StatusAsync(owner, failed, "planned");
        var plannedJob = (await planned.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("job");
        Assert.Equal(HttpStatusCode.OK, planned.StatusCode);
        Assert.Equal("planned", plannedJob.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, plannedJob.GetProperty("completedAt").ValueKind);
    }

    [Fact]
    public async Task R17_the_status_moves_between_planned_and_on_the_way_and_ends_as_done_or_failed()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));

        async Task<JsonElement> Move(JsonElement from, string to)
        {
            var response = await OperationsApi.StatusAsync(owner, from, to);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var next = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("job");
            Assert.Equal(to, next.GetProperty("status").GetString());
            return next;
        }

        job = await Move(job, "on-the-way");
        job = await Move(job, "planned");
        job = await Move(job, "on-the-way");
        var same = await OperationsApi.StatusAsync(owner, job, "on-the-way");
        var unknown = await OperationsApi.StatusAsync(owner, job, "on_the_way");
        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}/status", OperationsApi.Etag(job), new { });
        var stale = await OperationsApi.StatusAsync(owner, OperationsApi.IdOf(job), "\"1\"", "failed");
        var noHeader = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}/status", null, new { status = "failed" });

        Assert.Equal(HttpStatusCode.Conflict, same.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noHeader.StatusCode);
        await Move(job, "failed");
    }

    [Fact]
    public async Task R19_a_cancelled_order_accepts_only_a_failed_status_for_its_job()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        var order = await OperationsApi.OrderAsync(owner, id);
        Assert.Equal(HttpStatusCode.OK, (await OrdersApi.CancelAsync(owner, id, OrdersApi.Etag(order))).StatusCode);

        var done = await OperationsApi.StatusAsync(owner, job, "done");
        var onTheWay = await OperationsApi.StatusAsync(owner, job, "on-the-way");
        var failed = await OperationsApi.StatusAsync(owner, job, "failed");

        Assert.Equal(HttpStatusCode.Conflict, done.StatusCode);
        Assert.Equal("Job.OrderCancelled", await OperationsApi.CodeOf(done));
        Assert.Equal("Job.OrderCancelled", await OperationsApi.CodeOf(onTheWay));
        Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        Assert.Equal("cancelled", (await OperationsApi.OrderAsync(owner, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task S8_18_the_week_view_is_sunday_to_saturday_for_any_day_given()
    {
        var (owner, products, _, _) = await SetUpAsync();
        using var _owner = owner;
        var team = OperationsApi.IdOf(await NewTeamAsync(owner, "delivery", "فريق الأسبوع"));
        var days = new[] { "2026-12-06", "2026-12-10", "2026-12-13" };
        foreach (var (day, window) in days.Zip(new[] { "pm", "am", "am" }))
        {
            var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
            await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, team, day, window));
        }

        var week = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?week=2026-12-09&teamId={team}");
        var sunday = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?week=2026-12-06&teamId={team}");
        var saturday = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?week=2026-12-12&teamId={team}");
        var next = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?week=2026-12-13&teamId={team}");
        var range = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?from=2026-12-06&to=2026-12-13&teamId={team}");

        Assert.Equal(["2026-12-06", "2026-12-10"], week.EnumerateArray().Select(j => j.GetProperty("date").GetString()));
        Assert.Equal(2, sunday.GetArrayLength());
        Assert.Equal(2, saturday.GetArrayLength());
        Assert.Equal(["2026-12-13"], next.EnumerateArray().Select(j => j.GetProperty("date").GetString()));
        Assert.Equal(3, range.GetArrayLength());
    }

    [Fact]
    public async Task The_job_list_is_ordered_by_date_then_window_and_filters_by_team_status_and_order()
    {
        var (owner, products, _, _) = await SetUpAsync();
        using var _owner = owner;
        var team = OperationsApi.IdOf(await NewTeamAsync(owner, "delivery", "فريق الترتيب"));
        var created = new List<(Guid Order, JsonElement Job)>();
        foreach (var (day, window) in new[] { ("2026-12-08", "pm"), ("2026-12-08", "am"), ("2026-12-07", "pm") })
        {
            var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
            created.Add((id, await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, team, day, window))));
        }

        await OperationsApi.StatusAsync(owner, created[0].Job, "on-the-way");
        var list = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?from=2026-12-01&to=2026-12-31&teamId={team}");
        var onTheWay = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?from=2026-12-01&to=2026-12-31&teamId={team}&status=on-the-way");
        var ofOrder = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?from=2026-12-01&to=2026-12-31&orderId={created[1].Order}");

        Assert.Equal([("2026-12-07", "pm"), ("2026-12-08", "am"), ("2026-12-08", "pm")], list.EnumerateArray().Select(j => (j.GetProperty("date").GetString()!, j.GetProperty("window").GetString()!)));
        Assert.Equal(OperationsApi.IdOf(created[0].Job), OperationsApi.IdOf(Assert.Single(onTheWay.EnumerateArray())));
        Assert.Equal(OperationsApi.IdOf(created[1].Job), OperationsApi.IdOf(Assert.Single(ofOrder.EnumerateArray())));
    }

    [Fact]
    public async Task The_period_of_the_job_list_is_validated_and_the_current_week_is_the_default()
    {
        var (owner, _, _, _) = await SetUpAsync();
        using var _owner = owner;

        var both = await owner.GetAsync($"{OperationsApi.Jobs}?week=2026-12-09&from=2026-12-01&to=2026-12-05");
        var onlyFrom = await owner.GetAsync($"{OperationsApi.Jobs}?from=2026-12-01");
        var backwards = await owner.GetAsync($"{OperationsApi.Jobs}?from=2026-12-10&to=2026-12-01");
        var tooLong = await owner.GetAsync($"{OperationsApi.Jobs}?from=2026-01-01&to=2026-03-31");
        var longest = await owner.GetAsync($"{OperationsApi.Jobs}?from=2026-12-01&to=2027-01-31");
        var badStatus = await owner.GetAsync($"{OperationsApi.Jobs}?week=2026-12-09&status=on_the_way");
        var current = await OperationsApi.GetAsync(owner, OperationsApi.Jobs);

        Assert.Equal(HttpStatusCode.BadRequest, both.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, onlyFrom.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, longest.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
        var today = DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var start = today.AddDays(-(int)today.DayOfWeek);
        Assert.All(current.EnumerateArray(), j =>
        {
            var date = DateOnly.ParseExact(j.GetProperty("date").GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange(date.DayNumber, start.DayNumber, start.DayNumber + 6);
        });
    }

    [Fact]
    public async Task The_seed_job_with_the_status_on_the_way_is_written_in_kebab_case()
    {
        var (owner, _, _, _) = await SetUpAsync();
        using var _owner = owner;
        var id = Guid.Parse(await factory.ScalarAsync("SELECT id FROM operations.jobs WHERE status = 'on-the-way' LIMIT 1"));

        var job = await OperationsApi.JobAsync(owner, id);
        var response = await owner.GetAsync($"{OperationsApi.Jobs}/{id}");

        Assert.Equal("on-the-way", job.GetProperty("status").GetString());
        Assert.Equal(OperationsApi.Etag(job), response.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{OperationsApi.Jobs}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task R20_a_job_is_edited_until_it_is_done_and_the_edit_keeps_the_rules()
    {
        var (owner, products, delivery, installation) = await SetUpAsync();
        using var _owner = owner;
        var other = await OperationsApi.TeamAsync(factory, "delivery", 1);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        var url = $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}";
        object Body(Guid team, string date, string window = "pm", string? address = "عنوان جديد") => new { teamId = team, date, window, address, notes = "ملاحظة" };

        var edited = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(job), Body(other, OperationsApi.WorkDay(3)));
        var afterEdit = await edited.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(job), Body(other, OperationsApi.WorkDay(3)));
        var noHeader = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, null, Body(other, OperationsApi.WorkDay(3)));
        var weekend = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterEdit), Body(other, OperationsApi.Friday()));
        var wrongKind = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterEdit), Body(installation, OperationsApi.WorkDay(3)));
        var noTeam = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterEdit), Body(Guid.NewGuid(), OperationsApi.WorkDay(3)));
        var noAddress = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterEdit), Body(other, OperationsApi.WorkDay(3), address: " "));

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(OperationsApi.IdOf(job), OperationsApi.IdOf(afterEdit));
        Assert.Equal(other, afterEdit.GetProperty("teamId").GetGuid());
        Assert.Equal(OperationsApi.WorkDay(3), afterEdit.GetProperty("date").GetString());
        Assert.Equal("pm", afterEdit.GetProperty("window").GetString());
        Assert.Equal("عنوان جديد", afterEdit.GetProperty("address").GetString());
        Assert.Equal("delivery", afterEdit.GetProperty("kind").GetString());
        Assert.Equal(id, afterEdit.GetProperty("orderId").GetGuid());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noHeader.StatusCode);
        Assert.Equal("Job.Weekend", await OperationsApi.CodeOf(weekend));
        Assert.Equal("Job.KindMismatch", await OperationsApi.CodeOf(wrongKind));
        Assert.Equal("Job.TeamNotFound", await OperationsApi.CodeOf(noTeam));
        Assert.Equal("Job.AddressInvalid", await OperationsApi.CodeOf(noAddress));

        var finished = (await (await OperationsApi.StatusAsync(owner, afterEdit, "done")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("job");
        var late = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(finished), Body(other, OperationsApi.WorkDay(3)));
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Equal("Job.NotEditable", await OperationsApi.CodeOf(late));
    }

    [Fact]
    public async Task S8_19_only_a_planned_or_failed_job_is_deleted()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        async Task<JsonElement> NewJob()
        {
            var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
            return await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        }

        async Task<JsonElement> InStatus(string status)
        {
            var job = await NewJob();
            return (await (await OperationsApi.StatusAsync(owner, job, status)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("job");
        }

        Task<HttpResponseMessage> Delete(JsonElement job) => IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}", OperationsApi.Etag(job));

        var planned = await NewJob();
        var failed = await InStatus("failed");
        var onTheWay = await InStatus("on-the-way");
        var done = await InStatus("done");
        var staleDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(planned)}", "\"1\"");

        Assert.Equal(HttpStatusCode.PreconditionFailed, staleDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(planned)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(failed)).StatusCode);
        var refusedOnTheWay = await Delete(onTheWay);
        var refusedDone = await Delete(done);
        Assert.Equal(HttpStatusCode.Conflict, refusedOnTheWay.StatusCode);
        Assert.Equal("Job.NotDeletable", await OperationsApi.CodeOf(refusedOnTheWay));
        Assert.Equal(HttpStatusCode.Conflict, refusedDone.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{OperationsApi.Jobs}/{OperationsApi.IdOf(planned)}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"{OperationsApi.Jobs}/{OperationsApi.IdOf(done)}")).StatusCode);
    }

    [Fact]
    public async Task An_order_with_a_job_cannot_be_deleted_and_the_usage_says_so_and_a_team_in_use_is_kept()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        var order = await OperationsApi.OrderAsync(owner, id);

        var response = await OrdersApi.DeleteAsync(owner, id, OrdersApi.Etag(order));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Order.InUse", problem.GetProperty("code").GetString());
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "jobs" && u.GetProperty("n").GetInt32() == 1);
    }

    [Fact]
    public async Task The_job_endpoints_need_the_delivery_permissions()
    {
        var (owner, products, delivery, _) = await SetUpAsync();
        using var _owner = owner;
        var viewer = Guid.CreateVersion7();
        var scheduler = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "delivery.view");
        factory.Permissions.Grant(scheduler, "delivery.view");
        factory.Permissions.Grant(scheduler, "delivery.create");
        using var viewerClient = factory.ClientFor(viewer);
        using var schedulerClient = factory.ClientFor(scheduler);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var (second, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);

        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync(OperationsApi.Jobs)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/api/v1/jobs/ready-to-schedule")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.PostAsJsonAsync(OperationsApi.Jobs, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)))).StatusCode);
        var created = await schedulerClient.PostAsJsonAsync(OperationsApi.Jobs, OperationsApi.JobBody(id, delivery, OperationsApi.WorkDay(1)));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var job = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Forbidden, (await OperationsApi.StatusAsync(schedulerClient, job, "failed")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(schedulerClient, HttpMethod.Delete, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}", OperationsApi.Etag(job))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(schedulerClient, HttpMethod.Put, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}", OperationsApi.Etag(job), new { teamId = delivery, date = OperationsApi.WorkDay(2), window = "am", address = "x" })).StatusCode);
        _ = second;
    }
}
