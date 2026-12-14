using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Files;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;
using Rawaq.IntegrationTests.Surveys;

namespace Rawaq.IntegrationTests.Tech;

/// <summary>Spec 17 section 8: the technician app endpoints, always scoped to the caller's teams, with idempotent replays.</summary>
[Collection(ApiCollection.Name)]
public sealed class TechnicianAppTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => TechApi.ResetAsync(factory);

    public Task DisposeAsync() => TechApi.ResetAsync(factory);

    private Task<Guid> Team(string kind, int index = 0) => OperationsApi.TeamAsync(factory, kind, index);

    [Fact]
    public async Task S17_1_me_lists_the_active_teams_of_the_user_and_an_unlinked_user_has_none()
    {
        var (installation, delivery) = (await Team("installation"), await Team("delivery"));
        var (tech, id) = await TechApi.TechnicianAsync(factory, [installation, delivery], "delivery.view", "delivery.edit");
        await factory.ExecuteAsync($"UPDATE operations.teams SET active = false WHERE id = '{delivery}';");
        using var _ = tech;
        var (unlinked, _) = await TechApi.TechnicianAsync(factory, []);
        using var __ = unlinked;

        var me = await TechApi.GetOkAsync(tech, "/me");
        var none = await TechApi.GetOkAsync(unlinked, "/me");
        var agenda = await TechApi.GetOkAsync(unlinked, "/agenda");

        Assert.Equal(id, me.GetProperty("id").GetGuid());
        Assert.Equal(installation, Assert.Single(me.GetProperty("teams").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal("installation", me.GetProperty("teams")[0].GetProperty("kind").GetString());
        Assert.Contains("فني تجريبي", me.GetProperty("teams")[0].GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.True(me.GetProperty("can").GetProperty("editJobs").GetBoolean());
        Assert.False(me.GetProperty("can").GetProperty("viewVisits").GetBoolean());
        Assert.Equal(TechApi.Iso(TechApi.Today()), me.GetProperty("today").GetString());
        Assert.Empty(none.GetProperty("teams").EnumerateArray());
        Assert.True(none.GetProperty("can").GetProperty("viewVisits").GetBoolean());
        Assert.Empty(agenda.GetProperty("today").EnumerateArray());
        Assert.Empty(agenda.GetProperty("upcoming").EnumerateArray());
    }

    [Fact]
    public async Task S17_2_the_agenda_splits_the_jobs_of_my_teams_into_today_upcoming_and_recent()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (mine, other) = (await Team("delivery"), await Team("delivery", 1));
        var today = await TechApi.DeliveryJobAsync(factory, owner, products, mine);
        var later = await TechApi.DeliveryJobAsync(factory, owner, products, mine, 3);
        var soon = await TechApi.DeliveryJobAsync(factory, owner, products, mine, 1);
        var before = await TechApi.DeliveryJobAsync(factory, owner, products, mine, -2);
        var longAgo = await TechApi.DeliveryJobAsync(factory, owner, products, mine, -5);
        var far = await TechApi.DeliveryJobAsync(factory, owner, products, mine, 20);
        var theirs = await TechApi.DeliveryJobAsync(factory, owner, products, other);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [mine]);
        using var _ = tech;

        var agenda = await TechApi.GetOkAsync(tech, "/agenda");
        var made = new HashSet<Guid>([.. new[] { today, later, soon, before, longAgo, far, theirs }.Select(OperationsApi.IdOf)]);
        IEnumerable<Guid> Mine(string section) => TechApi.Ids(agenda.GetProperty(section)).Where(made.Contains);

        var item = Assert.Single(agenda.GetProperty("today").EnumerateArray(), i => made.Contains(i.GetProperty("id").GetGuid()));
        Assert.Equal(OperationsApi.IdOf(today), item.GetProperty("id").GetGuid());
        Assert.Equal("job", item.GetProperty("type").GetString());
        Assert.Equal("delivery", item.GetProperty("kind").GetString());
        Assert.Equal("planned", item.GetProperty("status").GetString());
        Assert.Equal(today.GetProperty("orderNo").GetString(), item.GetProperty("orderNo").GetString());
        Assert.Equal(2, item.GetProperty("doors").GetInt32());
        Assert.Equal(today.GetProperty("version").GetUInt32(), item.GetProperty("version").GetUInt32());
        Assert.False(string.IsNullOrEmpty(item.GetProperty("teamName").GetString()));
        Assert.Equal([OperationsApi.IdOf(soon), OperationsApi.IdOf(later)], Mine("upcoming"));
        Assert.Equal([OperationsApi.IdOf(before), OperationsApi.IdOf(longAgo)], Mine("recent"));
        var all = TechApi.Ids(agenda.GetProperty("today")).Concat(TechApi.Ids(agenda.GetProperty("upcoming"))).Concat(TechApi.Ids(agenda.GetProperty("recent")));
        Assert.DoesNotContain(OperationsApi.IdOf(theirs), all);
        Assert.DoesNotContain(OperationsApi.IdOf(far), all);
    }

    [Fact]
    public async Task S17_3_a_scheduled_visit_shows_for_aftersales_view_and_a_driver_without_it_neither_sees_nor_opens_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (ticket, team) = await ScheduledVisitAsync(owner);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        var (driver, _) = await TechApi.TechnicianAsync(factory, [team], "delivery.view", "delivery.edit");
        using var _ = tech;
        using var __ = driver;

        var agenda = await TechApi.GetOkAsync(tech, "/agenda");
        var driverAgenda = await TechApi.GetOkAsync(driver, "/agenda");
        var forbidden = await driver.GetAsync($"{TechApi.Base}/visits/{AftersalesApi.IdOf(ticket)}");

        var visit = Assert.Single(agenda.GetProperty("upcoming").EnumerateArray().Concat(agenda.GetProperty("today").EnumerateArray()), i => i.GetProperty("type").GetString() == "visit");
        Assert.Equal("visit", visit.GetProperty("type").GetString());
        Assert.Equal("service", visit.GetProperty("kind").GetString());
        Assert.Equal("scheduled", visit.GetProperty("status").GetString());
        Assert.Equal(ticket.GetProperty("no").GetString(), visit.GetProperty("ticketNo").GetString());
        Assert.DoesNotContain(driverAgenda.GetProperty("upcoming").EnumerateArray().Concat(driverAgenda.GetProperty("today").EnumerateArray()), i => i.GetProperty("type").GetString() == "visit");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task S17_4_a_job_of_my_team_has_the_customer_links_the_doors_and_the_next_statuses_and_another_team_job_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (mine, other) = (await Team("delivery"), await Team("delivery", 1));
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, mine);
        var theirs = await TechApi.DeliveryJobAsync(factory, owner, products, other);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [mine]);
        using var _ = tech;

        var response = await tech.GetAsync($"{TechApi.Base}/jobs/{OperationsApi.IdOf(job)}");
        var missing = await tech.GetAsync($"{TechApi.Base}/jobs/{OperationsApi.IdOf(theirs)}");
        var detail = await TechApi.BodyOf(response);

        await TechApi.AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal(OperationsApi.Etag(job), TechApi.ETagOf(response));
        Assert.Equal(job.GetProperty("orderNo").GetString(), detail.GetProperty("orderNo").GetString());
        Assert.False(string.IsNullOrEmpty(detail.GetProperty("customer").GetProperty("name").GetString()));
        Assert.StartsWith("https://wa.me/", detail.GetProperty("customer").GetProperty("whatsappUrl").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("https://www.google.com/maps/search/?api=1&query=", detail.GetProperty("mapUrl").GetString(), StringComparison.Ordinal);
        var door = Assert.Single(detail.GetProperty("doors").EnumerateArray());
        Assert.Equal(2, door.GetProperty("qty").GetInt32());
        Assert.Equal("90 × 210", door.GetProperty("size").GetString());
        Assert.False(string.IsNullOrEmpty(door.GetProperty("product").GetString()));
        Assert.Equal(["done", "failed", "on-the-way"], detail.GetProperty("allowedStatuses").EnumerateArray().Select(s => s.GetString()!).Order(StringComparer.Ordinal));
        Assert.False(detail.GetProperty("signatureRequired").GetBoolean());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("signature").ValueKind);
        Assert.Equal(0, detail.GetProperty("photos").GetInt32());
        Assert.DoesNotContain("price", AftersalesApi.PropertyNames(detail), StringComparer.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("Job.NotFound", await OperationsApi.CodeOf(missing));
    }

    [Fact]
    public async Task S17_5_a_status_move_needs_if_match_refuses_an_old_etag_and_another_team_job()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (mine, other) = (await Team("delivery"), await Team("delivery", 1));
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, mine);
        var theirs = await TechApi.DeliveryJobAsync(factory, owner, products, other);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [mine]);
        using var _ = tech;
        var id = OperationsApi.IdOf(job);

        var noIfMatch = await TechApi.SendAsync(tech, HttpMethod.Post, $"/jobs/{id}/status", null, new { status = "on-the-way" });
        var moved = await TechApi.StatusAsync(tech, id, OperationsApi.Etag(job), "on-the-way");
        var stale = await TechApi.StatusAsync(tech, id, OperationsApi.Etag(job), "planned");
        var foreign = await TechApi.StatusAsync(tech, OperationsApi.IdOf(theirs), OperationsApi.Etag(theirs), "on-the-way");

        Assert.Equal((HttpStatusCode)428, noIfMatch.StatusCode);
        await TechApi.AssertStatus(HttpStatusCode.OK, moved);
        var body = await TechApi.BodyOf(moved);
        Assert.Equal("on-the-way", body.GetProperty("status").GetString());
        Assert.Equal($"\"{body.GetProperty("version").GetUInt32()}\"", TechApi.ETagOf(moved));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("planned", (await OperationsApi.JobAsync(owner, OperationsApi.IdOf(theirs))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task S17_6_the_same_key_replays_without_doing_it_again_and_a_key_reused_or_malformed_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await Team("delivery");
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, team);
        var another = await TechApi.DeliveryJobAsync(factory, owner, products, team);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        using var _ = tech;
        var (id, key) = (OperationsApi.IdOf(job), Guid.NewGuid());

        var first = await TechApi.StatusAsync(tech, id, OperationsApi.Etag(job), "on-the-way", key);
        var after = await OperationsApi.JobAsync(owner, id);
        var replay = await TechApi.StatusAsync(tech, id, OperationsApi.Etag(job), "on-the-way", key);
        var reused = await TechApi.StatusAsync(tech, OperationsApi.IdOf(another), OperationsApi.Etag(another), "on-the-way", key);
        var malformed = await TechApi.SendAsync(tech, HttpMethod.Post, $"/jobs/{id}/status", OperationsApi.Etag(after), new { status = "planned" }, rawKey: "abc");

        await TechApi.AssertStatus(HttpStatusCode.OK, first);
        Assert.False(TechApi.IsReplay(first));
        await TechApi.AssertStatus(HttpStatusCode.OK, replay);
        Assert.True(TechApi.IsReplay(replay));
        Assert.Equal("on-the-way", (await TechApi.BodyOf(replay)).GetProperty("status").GetString());
        Assert.Equal(after.GetProperty("version").GetUInt32(), (await OperationsApi.JobAsync(owner, id)).GetProperty("version").GetUInt32());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.tech_requests WHERE key = '{key}' AND operation = 'job-status'"));
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Equal("Tech.KeyReused", await OperationsApi.CodeOf(reused));
        Assert.Equal("planned", (await OperationsApi.JobAsync(owner, OperationsApi.IdOf(another))).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("Tech.KeyInvalid", await OperationsApi.CodeOf(malformed));
    }

    [Fact]
    public async Task S17_7_a_required_signature_blocks_done_until_the_technician_has_the_customer_sign()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await Team("installation");
        var (orderId, _) = await AftersalesApi.OrderAtDeliveredAsync(owner, products, 1);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, OperationsApi.WorkDay(1)));
        await FilesApi.SetAsync(factory, "require_installation_signature = true");
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        using var _ = tech;
        var id = OperationsApi.IdOf(job);

        var refused = await TechApi.StatusAsync(tech, id, OperationsApi.Etag(job), "done");
        var signed = await FilesApi.SignAsync(tech, "job", id, FilesApi.Pad(), "منى الحربي");
        var detail = await TechApi.GetOkAsync(tech, $"/jobs/{id}");
        var done = await TechApi.StatusAsync(tech, id, OperationsApi.Etag(job), "done");

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Job.SignatureRequired", await OperationsApi.CodeOf(refused));
        await TechApi.AssertStatus(HttpStatusCode.Created, signed);
        Assert.True(detail.GetProperty("signatureRequired").GetBoolean());
        Assert.Equal("منى الحربي", detail.GetProperty("signature").GetProperty("name").GetString());
        await TechApi.AssertStatus(HttpStatusCode.OK, done);
        Assert.Equal("done", (await TechApi.BodyOf(done)).GetProperty("status").GetString());
        Assert.Equal(5, (await OperationsApi.OrderAsync(owner, orderId)).GetProperty("stage").GetInt32());
    }

    [Fact]
    public async Task S17_8_a_photo_the_technician_uploads_on_the_job_is_counted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await Team("delivery");
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, team);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        using var _ = tech;

        await FilesApi.UploadOkAsync(tech, "job", OperationsApi.IdOf(job), FilesApi.Jpeg(80, 60));

        Assert.Equal(1, (await TechApi.GetOkAsync(tech, $"/jobs/{OperationsApi.IdOf(job)}")).GetProperty("photos").GetInt32());
    }

    [Fact]
    public async Task S17_9_a_field_note_is_added_once_per_key_and_must_have_text()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await Team("delivery");
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, team);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        using var _ = tech;
        var (id, key) = (OperationsApi.IdOf(job), Guid.NewGuid());

        var created = await TechApi.NoteAsync(tech, "jobs", id, "  الزبون طلب نأجّل الباب الثاني  ", key);
        var replay = await TechApi.NoteAsync(tech, "jobs", id, "  الزبون طلب نأجّل الباب الثاني  ", key);
        var empty = await TechApi.NoteAsync(tech, "jobs", id, "   ");
        var tooLong = await TechApi.NoteAsync(tech, "jobs", id, new string('x', 501));
        var detail = await TechApi.GetOkAsync(tech, $"/jobs/{id}");

        await TechApi.AssertStatus(HttpStatusCode.Created, created);
        var note = await TechApi.BodyOf(created);
        Assert.Equal("الزبون طلب نأجّل الباب الثاني", note.GetProperty("text").GetString());
        Assert.True(note.GetProperty("mine").GetBoolean());
        await TechApi.AssertStatus(HttpStatusCode.OK, replay);
        Assert.True(TechApi.IsReplay(replay));
        Assert.Equal(note.GetProperty("id").GetGuid(), (await TechApi.BodyOf(replay)).GetProperty("id").GetGuid());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.field_notes WHERE job_id = '{id}'"));
        Assert.Equal("FieldNote.Invalid", await OperationsApi.CodeOf(empty));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(note.GetProperty("id").GetGuid(), Assert.Single(detail.GetProperty("fieldNotes").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE entity_id = '{id}' AND text LIKE 'ملاحظة ميدانية%'"));
    }

    [Fact]
    public async Task S17_10_a_visit_shows_its_door_and_is_done_with_a_resolution_note_once()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (ticket, team) = await ScheduledVisitAsync(owner);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        using var _ = tech;
        var id = AftersalesApi.IdOf(ticket);
        var key = Guid.NewGuid();

        var response = await tech.GetAsync($"{TechApi.Base}/visits/{id}");
        var visit = await TechApi.BodyOf(response);
        var etag = TechApi.ETagOf(response);
        var noNote = await TechApi.SendAsync(tech, HttpMethod.Post, $"/visits/{id}/done", etag, new { resolutionNote = "" });
        var done = await TechApi.SendAsync(tech, HttpMethod.Post, $"/visits/{id}/done", etag, new { resolutionNote = "تم ضبط المفصلات" }, key);
        var replay = await TechApi.SendAsync(tech, HttpMethod.Post, $"/visits/{id}/done", etag, new { resolutionNote = "تم ضبط المفصلات" }, key);
        var note = await TechApi.NoteAsync(tech, "visits", id, "الزبون راضي");

        Assert.Equal(ticket.GetProperty("no").GetString(), visit.GetProperty("no").GetString());
        Assert.StartsWith(ticket.GetProperty("orderNo").GetString()!, visit.GetProperty("door").GetProperty("code").GetString(), StringComparison.Ordinal);
        Assert.True(visit.GetProperty("canComplete").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, noNote.StatusCode);
        Assert.Equal("ServiceTicket.ResolutionRequired", await OperationsApi.CodeOf(noNote));
        await TechApi.AssertStatus(HttpStatusCode.OK, done);
        var completed = await TechApi.BodyOf(done);
        Assert.Equal("done", completed.GetProperty("status").GetString());
        Assert.False(completed.GetProperty("canComplete").GetBoolean());
        await TechApi.AssertStatus(HttpStatusCode.OK, replay);
        Assert.True(TechApi.IsReplay(replay));
        await TechApi.AssertStatus(HttpStatusCode.Created, note);
        Assert.Equal("done", (await AftersalesApi.TicketAsync(owner, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task S17_11_a_survey_takes_my_first_team_and_my_name_is_idempotent_and_the_list_is_mine_and_my_teams()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (mine, other) = (await Team("installation"), await Team("installation", 1));
        var (tech, _) = await TechApi.TechnicianAsync(factory, [mine]);
        using var _ = tech;
        var clientId = Guid.NewGuid();
        var body = SurveysApi.Body(clientId: clientId, surveyor: null);

        var created = await tech.PostAsync($"{TechApi.Base}/surveys", System.Net.Http.Json.JsonContent.Create(body));
        var again = await tech.PostAsync($"{TechApi.Base}/surveys", System.Net.Http.Json.JsonContent.Create(body));
        var foreign = await tech.PostAsync($"{TechApi.Base}/surveys", System.Net.Http.Json.JsonContent.Create(SurveysApi.Body(teamId: other)));
        var teams = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(teamId: mine));
        var others = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(teamId: other));
        var list = await TechApi.GetOkAsync(tech, "/surveys");

        await TechApi.AssertStatus(HttpStatusCode.Created, created);
        var survey = await TechApi.BodyOf(created);
        Assert.Equal(mine, survey.GetProperty("teamId").GetGuid());
        Assert.Equal("Test User", survey.GetProperty("surveyor").GetString());
        await TechApi.AssertStatus(HttpStatusCode.OK, again);
        Assert.Equal(SurveysApi.IdOf(survey), SurveysApi.IdOf(await TechApi.BodyOf(again)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, foreign.StatusCode);
        Assert.Equal("Tech.TeamNotYours", await OperationsApi.CodeOf(foreign));
        var ids = TechApi.Ids(list.GetProperty("items")).ToList();
        Assert.Contains(SurveysApi.IdOf(survey), ids);
        Assert.Contains(SurveysApi.IdOf(teams), ids);
        Assert.DoesNotContain(SurveysApi.IdOf(others), ids);
        Assert.Equal(2, ids.Count);
    }

    [Fact]
    public async Task S17_12_my_draft_survey_is_edited_and_submitted_once_and_another_team_survey_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (mine, other) = (await Team("installation"), await Team("installation", 1));
        var (tech, _) = await TechApi.TechnicianAsync(factory, [mine]);
        using var _ = tech;
        var survey = await TechApi.BodyOf(await tech.PostAsync($"{TechApi.Base}/surveys", System.Net.Http.Json.JsonContent.Create(SurveysApi.Body(clientId: Guid.NewGuid()))));
        var others = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(teamId: other));
        var id = SurveysApi.IdOf(survey);
        var key = Guid.NewGuid();

        var edited = await TechApi.SendAsync(tech, HttpMethod.Put, $"/surveys/{id}", SurveysApi.Etag(survey), SurveysApi.Body(openings: [SurveysApi.Opening(), SurveysApi.Opening("المدخل", 100, 220)]));
        var etag = TechApi.ETagOf(edited);
        var submitted = await TechApi.SendAsync(tech, HttpMethod.Post, $"/surveys/{id}/submit", etag, key: key);
        var replay = await TechApi.SendAsync(tech, HttpMethod.Post, $"/surveys/{id}/submit", etag, key: key);
        var hidden = await tech.GetAsync($"{TechApi.Base}/surveys/{SurveysApi.IdOf(others)}");
        var foreignEdit = await TechApi.SendAsync(tech, HttpMethod.Put, $"/surveys/{SurveysApi.IdOf(others)}", SurveysApi.Etag(others), SurveysApi.Body());

        await TechApi.AssertStatus(HttpStatusCode.OK, edited);
        Assert.Equal(2, (await TechApi.BodyOf(edited)).GetProperty("openings").GetArrayLength());
        await TechApi.AssertStatus(HttpStatusCode.OK, submitted);
        Assert.Equal("submitted", (await TechApi.BodyOf(submitted)).GetProperty("status").GetString());
        await TechApi.AssertStatus(HttpStatusCode.OK, replay);
        Assert.True(TechApi.IsReplay(replay));
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal("Survey.NotFound", await OperationsApi.CodeOf(hidden));
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);
    }

    [Fact]
    public async Task S17_13_anonymous_is_401_without_delivery_view_is_403_and_view_only_cannot_write()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await Team("delivery");
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, team);
        var id = OperationsApi.IdOf(job);
        using var anonymous = factory.CreateClient();
        var (nothing, _) = await TechApi.TechnicianAsync(factory, [team], "orders.view");
        var (viewer, _) = await TechApi.TechnicianAsync(factory, [team], "delivery.view");
        using var _ = nothing;
        using var __ = viewer;

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{TechApi.Base}/agenda")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nothing.GetAsync($"{TechApi.Base}/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync($"{TechApi.Base}/jobs/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await TechApi.StatusAsync(viewer, id, OperationsApi.Etag(job), "on-the-way")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await TechApi.NoteAsync(viewer, "jobs", id, "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync($"{TechApi.Base}/surveys", System.Net.Http.Json.JsonContent.Create(SurveysApi.Body()))).StatusCode);
    }

    [Fact]
    public async Task S17_14_the_daily_cleanup_removes_keys_older_than_30_days()
    {
        var (old, recent) = (Guid.NewGuid(), Guid.NewGuid());
        await factory.ExecuteAsync($"""
            INSERT INTO operations.tech_requests (key, user_id, operation, target_id, created_at) VALUES
                ('{old}', '{Guid.NewGuid()}', 'job-status', '{Guid.NewGuid()}', now() - interval '31 days'),
                ('{recent}', '{Guid.NewGuid()}', 'job-note', '{Guid.NewGuid()}', now() - interval '1 day');
            """);

        var result = await factory.Services.GetRequiredService<DailyTaskRunner>().RunNowAsync("tech-requests-cleanup", CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM operations.tech_requests WHERE key = '{old}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.tech_requests WHERE key = '{recent}'"));
    }

    [Fact]
    public async Task S17_15_the_notes_of_a_deleted_job_go_with_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await Team("delivery");
        var job = await TechApi.DeliveryJobAsync(factory, owner, products, team);
        var (tech, _) = await TechApi.TechnicianAsync(factory, [team]);
        using var _ = tech;
        var id = OperationsApi.IdOf(job);
        await TechApi.AssertStatus(HttpStatusCode.Created, await TechApi.NoteAsync(tech, "jobs", id, "ملاحظة"));

        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Jobs}/{id}", OperationsApi.Etag(job));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM operations.field_notes WHERE job_id = '{id}'"));
    }

    /// <summary>A service ticket on a door of an installed order, scheduled for the first installation team on the next working day.</summary>
    private async Task<(JsonElement Ticket, Guid Team)> ScheduledVisitAsync(HttpClient owner)
    {
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var unit = await AftersalesApi.FirstUnitIdAsync(owner, orderId);
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unit);
        var team = await Team("installation");
        var scheduled = await AftersalesApi.ScheduleAsync(owner, ticket, OperationsApi.WorkDay(1), "am", team);
        Assert.True(scheduled.IsSuccessStatusCode, await scheduled.Content.ReadAsStringAsync());
        return (await AftersalesApi.TicketAsync(owner, AftersalesApi.IdOf(ticket)), team);
    }
}
