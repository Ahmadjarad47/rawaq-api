using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.11 to S19.13, S19.18 and S19.19 and the staff rules R10 to R15: warranty flag and charge, scheduling, the status graph, the delete rule, access and concurrency.</summary>
[Collection(ApiCollection.Name)]
public sealed class ServiceTicketTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    private async Task<(HttpClient Owner, Guid OrderId, Guid UnitId)> InstalledAsync(int qty = 2)
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, qty);
        return (owner, id, await AftersalesApi.FirstUnitIdAsync(owner, id));
    }

    [Fact]
    public async Task S19_11_a_door_out_of_warranty_gives_a_paid_ticket_that_takes_an_amount_and_a_ticket_in_warranty_refuses_one()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var inWarranty = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        Assert.True(inWarranty.GetProperty("inWarranty").GetBoolean());
        var refused = await AftersalesApi.UpdateTicketAsync(owner, inWarranty, inWarranty: true, charge: 15m);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("ServiceTicket.ChargeInWarranty", await AftersalesApi.CodeOf(refused));
        Assert.Equal(HttpStatusCode.OK, (await AftersalesApi.UpdateTicketAsync(owner, inWarranty, inWarranty: true, charge: 0m)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AftersalesApi.StatusAsync(owner, await AftersalesApi.TicketAsync(owner, AftersalesApi.IdOf(inWarranty)), "cancelled")).StatusCode);

        await AftersalesApi.ExpireWarrantyAsync(owner, unitId);
        var paid = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        Assert.False(paid.GetProperty("inWarranty").GetBoolean());
        var accepted = await AftersalesApi.UpdateTicketAsync(owner, paid, inWarranty: false, charge: 15.000m);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(15m, (await IdentityApi.JsonAsync(accepted)).GetProperty("chargeAmount").GetDecimal());
        var negative = await AftersalesApi.UpdateTicketAsync(owner, await AftersalesApi.TicketAsync(owner, AftersalesApi.IdOf(paid)), inWarranty: false, charge: -1m);
        Assert.Equal("ServiceTicket.ChargeInvalid", await AftersalesApi.CodeOf(negative));
    }

    [Fact]
    public async Task S19_12_scheduling_on_a_weekend_is_400_with_an_inactive_team_is_409_and_a_valid_one_is_scheduled_and_can_be_rescheduled_or_called_off()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var team = await OperationsApi.TeamAsync(factory, "installation");
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);

        var weekend = await AftersalesApi.ScheduleAsync(owner, ticket, OperationsApi.Friday(1), "am", team);
        var problem = await IdentityApi.JsonAsync(weekend);
        Assert.Equal(HttpStatusCode.BadRequest, weekend.StatusCode);
        Assert.Equal("ServiceTicket.ScheduleInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["visitDate"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        var past = await AftersalesApi.ScheduleAsync(owner, ticket, OrdersApi.DaysFromToday(-1), "am", team);
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);

        await factory.ExecuteAsync($"UPDATE operations.teams SET active = false WHERE id = '{team}'");
        var inactive = await AftersalesApi.ScheduleAsync(owner, ticket, OperationsApi.WorkDay(1), "am", team);
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        Assert.Equal("Team.Inactive", await AftersalesApi.CodeOf(inactive));
        await factory.ExecuteAsync($"UPDATE operations.teams SET active = true WHERE id = '{team}'");

        var scheduled = await AftersalesApi.ScheduleAsync(owner, ticket, OperationsApi.WorkDay(1), "pm", team);
        var body = await IdentityApi.JsonAsync(scheduled);
        Assert.Equal(HttpStatusCode.OK, scheduled.StatusCode);
        Assert.Equal("scheduled", body.GetProperty("status").GetString());
        Assert.Equal("pm", body.GetProperty("visitWindow").GetString());
        Assert.Equal(team, body.GetProperty("teamId").GetGuid());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'service' AND text_en LIKE '%scheduled%'"));

        var again = await AftersalesApi.ScheduleAsync(owner, body, OperationsApi.WorkDay(2), "am", team);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var calledOff = await AftersalesApi.StatusAsync(owner, await IdentityApi.JsonAsync(again), "open");
        var open = await IdentityApi.JsonAsync(calledOff);
        Assert.Equal("open", open.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, open.GetProperty("visitDate").ValueKind);
        Assert.Equal(JsonValueKind.Null, open.GetProperty("teamId").ValueKind);
    }

    [Fact]
    public async Task S19_13_done_needs_a_resolution_note_and_a_final_ticket_cannot_go_back_to_open()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);

        var noNote = await AftersalesApi.StatusAsync(owner, ticket, "done");
        Assert.Equal(HttpStatusCode.BadRequest, noNote.StatusCode);
        Assert.Equal("ServiceTicket.ResolutionRequired", await AftersalesApi.CodeOf(noNote));
        var shortNote = await AftersalesApi.StatusAsync(owner, ticket, "done", "ok");
        Assert.Equal(HttpStatusCode.BadRequest, shortNote.StatusCode);

        var done = await AftersalesApi.StatusAsync(owner, ticket, "done", "تم ضبط المفصلات وتزييتها.");
        var body = await IdentityApi.JsonAsync(done);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal("done", body.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("doneAt").ValueKind);

        var back = await AftersalesApi.StatusAsync(owner, body, "open");
        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
        Assert.Equal("ServiceTicket.InvalidTransition", await AftersalesApi.CodeOf(back));
        Assert.Equal("ServiceTicket.InvalidTransition", await AftersalesApi.CodeOf(await AftersalesApi.ScheduleAsync(owner, body, OperationsApi.WorkDay(1), "am", await OperationsApi.TeamAsync(factory, "installation"))));
        Assert.Equal("ServiceTicket.NotEditable", await AftersalesApi.CodeOf(await AftersalesApi.UpdateTicketAsync(owner, body, true)));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'service' AND text_en LIKE '%completed%'"));

        // A closed ticket (with its reason) is as final.
        var other = await AftersalesApi.CreateTicketOkAsync(owner, orderId, await AftersalesApi.FirstUnitIdAsync(owner, orderId) == unitId ? (await UnitsAsync(owner, orderId))[1] : unitId);
        var closed = await IdentityApi.JsonAsync(await AftersalesApi.StatusAsync(owner, other, "closed", "مكرر مع طلب سابق."));
        Assert.Equal("closed", closed.GetProperty("status").GetString());
        Assert.Equal("ServiceTicket.InvalidTransition", await AftersalesApi.CodeOf(await AftersalesApi.StatusAsync(owner, closed, "cancelled")));
    }

    private static async Task<Guid[]> UnitsAsync(HttpClient owner, Guid orderId) =>
        [.. (await AftersalesApi.UnitsOfAsync(owner, orderId)).GetProperty("items").EnumerateArray().Select(AftersalesApi.IdOf)];

    [Fact]
    public async Task A_staff_ticket_follows_r14_the_order_must_be_installed_the_door_must_belong_to_it_and_one_live_ticket_per_door()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var products = await OrdersApi.ProductsAsync(owner);
        var fresh = await OrdersApi.CreateSimpleAsync(owner, products);
        var other = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var otherUnit = await AftersalesApi.FirstUnitIdAsync(owner, other.Id);

        var notInstalled = await AftersalesApi.CreateTicketAsync(owner, OrdersApi.IdOf(fresh));
        Assert.Equal(HttpStatusCode.Conflict, notInstalled.StatusCode);
        Assert.Equal("ServiceTicket.OrderNotInstalled", await AftersalesApi.CodeOf(notInstalled));
        var wrongDoor = await AftersalesApi.CreateTicketAsync(owner, orderId, otherUnit);
        Assert.Equal(HttpStatusCode.BadRequest, wrongDoor.StatusCode);
        Assert.Equal("DoorUnit.NotInOrder", await AftersalesApi.CodeOf(wrongDoor));
        Assert.Equal("ServiceTicket.Invalid", await AftersalesApi.CodeOf(await AftersalesApi.CreateTicketAsync(owner, orderId, unitId, "قصير")));

        // On the whole order (no door): the name and phone default to the customer's, and it is in warranty while any door is.
        var wholeOrder = await AftersalesApi.CreateTicketOkAsync(owner, orderId);
        Assert.True(wholeOrder.GetProperty("inWarranty").GetBoolean());
        Assert.Equal(JsonValueKind.Null, wholeOrder.GetProperty("doorUnitId").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(wholeOrder.GetProperty("contactName").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(wholeOrder.GetProperty("contactPhone").GetString()));
        Assert.Equal("staff", wholeOrder.GetProperty("source").GetString());

        var first = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        var second = await AftersalesApi.CreateTicketAsync(owner, orderId, unitId);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("ServiceTicket.AlreadyOpen", await AftersalesApi.CodeOf(second));
        Assert.Equal(AftersalesApi.TicketNo(2), first.GetProperty("no").GetString());
        var third = await AftersalesApi.CreateTicketAsync(owner, orderId, (await UnitsAsync(owner, orderId))[1]);
        Assert.Equal(HttpStatusCode.Created, third.StatusCode);
        Assert.EndsWith("/service-tickets/" + AftersalesApi.IdOf(await IdentityApi.JsonAsync(third)), third.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.NotNull(third.Headers.ETag);
    }

    [Fact]
    public async Task R15_only_an_open_or_a_cancelled_ticket_without_a_visit_is_deleted()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var team = await OperationsApi.TeamAsync(factory, "installation");
        var open = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        var scheduled = await IdentityApi.JsonAsync(await AftersalesApi.ScheduleAsync(owner, open, OperationsApi.WorkDay(1), "am", team));

        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{AftersalesApi.Tickets}/{AftersalesApi.IdOf(scheduled)}", AftersalesApi.Etag(scheduled));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("ServiceTicket.NotDeletable", await AftersalesApi.CodeOf(refused));

        var cancelledWithVisit = await IdentityApi.JsonAsync(await AftersalesApi.StatusAsync(owner, scheduled, "cancelled"));
        Assert.Equal("ServiceTicket.NotDeletable", await AftersalesApi.CodeOf(await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{AftersalesApi.Tickets}/{AftersalesApi.IdOf(cancelledWithVisit)}", AftersalesApi.Etag(cancelledWithVisit))));

        var plain = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{AftersalesApi.Tickets}/{AftersalesApi.IdOf(plain)}", AftersalesApi.Etag(plain));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{AftersalesApi.Tickets}/{AftersalesApi.IdOf(plain)}")).StatusCode);
    }

    [Fact]
    public async Task The_list_filters_by_status_team_dates_warranty_and_text_and_the_counts_follow()
    {
        var (owner, orderId, unitId) = await InstalledAsync(3);
        using var _owner = owner;
        var team = await OperationsApi.TeamAsync(factory, "installation");
        var units = await UnitsAsync(owner, orderId);
        var a = await AftersalesApi.CreateTicketOkAsync(owner, orderId, units[0]);
        var b = await AftersalesApi.CreateTicketOkAsync(owner, orderId, units[1]);
        var day = OperationsApi.WorkDay(3);
        await AftersalesApi.ScheduleAsync(owner, b, day, "am", team);
        await AftersalesApi.ExpireWarrantyAsync(owner, units[2]);
        var c = await AftersalesApi.CreateTicketOkAsync(owner, orderId, units[2]);
        Assert.Equal(unitId, units[0]);

        async Task<JsonElement> ListAsync(string query) => await IdentityApi.JsonAsync(await owner.GetAsync($"{AftersalesApi.Tickets}?{query}"));
        Assert.Equal(3, (await ListAsync("pageSize=50")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ListAsync("status=scheduled")).GetProperty("total").GetInt32());
        Assert.Equal(2, (await ListAsync("status=open")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ListAsync($"teamId={team}")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ListAsync($"from={day}&to={day}")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ListAsync("inWarranty=false")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ListAsync("q=" + c.GetProperty("no").GetString())).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ListAsync("q=" + c.GetProperty("doorCode").GetString())).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{AftersalesApi.Tickets}?status=weird")).StatusCode);
        var row = (await ListAsync("status=scheduled")).GetProperty("items")[0];
        Assert.Equal(b.GetProperty("no").GetString(), row.GetProperty("no").GetString());
        Assert.Equal("am", row.GetProperty("visitWindow").GetString());
        Assert.False(string.IsNullOrEmpty(row.GetProperty("teamName").GetString()));
        Assert.Equal(a.GetProperty("orderNo").GetString(), row.GetProperty("orderNo").GetString());

        var counts = await IdentityApi.JsonAsync(await owner.GetAsync($"{AftersalesApi.Tickets}/counts"));
        Assert.Equal(2, counts.GetProperty("open").GetInt32());
        Assert.Equal(1, counts.GetProperty("scheduled").GetInt32());
        Assert.Equal(3, counts.GetProperty("all").GetInt32());
    }

    [Fact]
    public async Task S19_18_the_admin_links_need_a_sign_in_and_the_right_permission()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        using var anonymous = factory.CreateBareClient();
        using var viewer = AftersalesApi.ClientWith(factory, "aftersales.view");
        using var nobody = AftersalesApi.ClientWith(factory, "orders.view");
        var id = AftersalesApi.IdOf(ticket);

        foreach (var url in new[] { AftersalesApi.DoorUnits, $"{AftersalesApi.DoorUnits}/{unitId}", AftersalesApi.Tickets, $"{AftersalesApi.Tickets}/{id}", $"{AftersalesApi.Tickets}/counts", $"/api/v1/orders/{orderId}/door-units/stickers.pdf" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(url)).StatusCode);
        }

        // View alone does not create, edit or delete.
        Assert.Equal(HttpStatusCode.Forbidden, (await AftersalesApi.CreateTicketAsync(viewer, orderId, unitId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AftersalesApi.StatusAsync(viewer, ticket, "cancelled")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(viewer, HttpMethod.Post, $"{AftersalesApi.DoorUnits}/{unitId}/rotate-token", AftersalesApi.Etag(await AftersalesApi.UnitAsync(owner, unitId)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(viewer, HttpMethod.Delete, $"{AftersalesApi.Tickets}/{id}", AftersalesApi.Etag(ticket))).StatusCode);
        using var creator = AftersalesApi.ClientWith(factory, "aftersales.view", "aftersales.create");
        Assert.Equal(HttpStatusCode.Forbidden, (await AftersalesApi.StatusAsync(creator, ticket, "cancelled")).StatusCode);
        var other = (await UnitsAsync(owner, orderId))[1];
        Assert.Equal(HttpStatusCode.Created, (await AftersalesApi.CreateTicketAsync(creator, orderId, other)).StatusCode);
        using var editor = AftersalesApi.ClientWith(factory, "aftersales.view", "aftersales.edit");
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(editor, HttpMethod.Delete, $"{AftersalesApi.Tickets}/{id}", AftersalesApi.Etag(ticket))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AftersalesApi.StatusAsync(editor, ticket, "cancelled")).StatusCode);

        // The after-sales settings are a setup right.
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(viewer, HttpMethod.Put, "/api/v1/settings/aftersales", "\"1\"", new { warrantyDefaultMonths = 12, maintenanceIntervalMonths = 12 })).StatusCode);
    }

    [Fact]
    public async Task S19_19_editing_a_ticket_without_if_match_is_428_and_with_an_old_etag_is_412()
    {
        var (owner, orderId, unitId) = await InstalledAsync();
        using var _owner = owner;
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);
        var url = $"{AftersalesApi.Tickets}/{AftersalesApi.IdOf(ticket)}";
        var body = new { contactName = "سعاد", contactPhone = "+965 9900 3344", description = "الوصف الجديد للمشكلة هنا", inWarranty = true };

        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Put, url, null, body)).StatusCode);
        var first = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, AftersalesApi.Etag(ticket), body);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.NotNull(first.Headers.ETag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await IdentityApi.SendAsync(owner, HttpMethod.Put, url, AftersalesApi.Etag(ticket), body)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Post, url + "/status", null, new { status = "cancelled" })).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Post, url + "/schedule", null, new { visitDate = OperationsApi.WorkDay(1), visitWindow = "am", teamId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await IdentityApi.SendAsync(owner, HttpMethod.Post, url + "/status", AftersalesApi.Etag(ticket), new { status = "cancelled" })).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, null)).StatusCode);
    }
}
