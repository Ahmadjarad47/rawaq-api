using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.23 to S19.27: taking a door out of service (removed or replaced) and back (R22, R23), its public page, the service requests it refuses and the list filter.</summary>
[Collection(ApiCollection.Name)]
public sealed class DoorUnitDeactivationTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Reason = "استُبدل الباب بباب جديد";

    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    private async Task<(HttpClient Owner, Guid OrderId, Guid UnitId, string Token)> InstalledDoorAsync(int qty = 2)
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, qty);
        var unit = await AftersalesApi.FirstUnitIdAsync(owner, id);
        return (owner, id, unit, await AftersalesApi.TokenOfAsync(factory, unit));
    }

    private static Task<HttpResponseMessage> DeactivateAsync(HttpClient client, Guid unitId, string? etag, string? reason = Reason) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{AftersalesApi.DoorUnits}/{unitId}/deactivate", etag, new { reason });

    private static Task<HttpResponseMessage> ReactivateAsync(HttpClient client, Guid unitId, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{AftersalesApi.DoorUnits}/{unitId}/reactivate", etag);

    private static async Task<JsonElement> DeactivateOkAsync(HttpClient owner, Guid unitId)
    {
        var response = await DeactivateAsync(owner, unitId, AftersalesApi.Etag(await AftersalesApi.UnitAsync(owner, unitId)));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await IdentityApi.JsonAsync(response);
    }

    [Fact]
    public async Task S19_23_a_door_taken_out_of_service_keeps_its_reason_and_its_public_page_says_so_and_refuses_service_requests()
    {
        var (owner, orderId, unitId, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();

        var response = await DeactivateAsync(owner, unitId, AftersalesApi.Etag(await AftersalesApi.UnitAsync(owner, unitId)), "  " + Reason + "  ");
        var unit = await IdentityApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
        Assert.False(unit.GetProperty("active").GetBoolean());
        Assert.Equal(Reason, unit.GetProperty("inactiveReason").GetString());
        Assert.Equal(JsonValueKind.String, unit.GetProperty("inactiveSince").ValueKind);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE action = 'deactivate' AND entity_id = '{unitId}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE entity_id = '{unitId}' AND after::text LIKE '%{Reason}%'"));

        var page = await AftersalesApi.PublicDoorAsync(visitor, token);
        var body = await IdentityApi.JsonAsync(page);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.False(body.GetProperty("active").GetBoolean());
        Assert.False(body.GetProperty("canRequest").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("nextMaintenanceOn").ValueKind);
        Assert.DoesNotContain(Reason, body.GetRawText(), StringComparison.Ordinal);

        var request = await AftersalesApi.PublicRequestAsync(visitor, token);
        Assert.Equal(HttpStatusCode.Conflict, request.StatusCode);
        Assert.Equal("DoorUnit.Inactive", await AftersalesApi.CodeOf(request));
        var staff = await AftersalesApi.CreateTicketAsync(owner, orderId, unitId);
        Assert.Equal(HttpStatusCode.Conflict, staff.StatusCode);
        Assert.Equal("DoorUnit.Inactive", await AftersalesApi.CodeOf(staff));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM aftersales.service_tickets"));

        // The other door of the order is untouched.
        var other = AftersalesApi.IdOf((await AftersalesApi.UnitsOfAsync(owner, orderId)).GetProperty("items").EnumerateArray().First(i => AftersalesApi.IdOf(i) != unitId));
        Assert.Equal(HttpStatusCode.Created, (await AftersalesApi.CreateTicketAsync(owner, orderId, other)).StatusCode);
    }

    [Fact]
    public async Task S19_24_taking_a_door_out_needs_a_reason_if_match_and_aftersales_edit_and_happens_once()
    {
        var (owner, _, unitId, _) = await InstalledDoorAsync();
        using var _owner = owner;
        using var viewer = AftersalesApi.ClientWith(factory, "aftersales.view");
        var unit = await AftersalesApi.UnitAsync(owner, unitId);
        var etag = AftersalesApi.Etag(unit);

        Assert.Equal(HttpStatusCode.Forbidden, (await DeactivateAsync(viewer, unitId, etag)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReactivateAsync(viewer, unitId, etag)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await DeactivateAsync(owner, unitId, null)).StatusCode);
        foreach (var reason in new[] { null, "", "  ab ", new string('x', 201) })
        {
            var invalid = await DeactivateAsync(owner, unitId, etag, reason);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("DoorUnit.ReasonRequired", await AftersalesApi.CodeOf(invalid));
        }

        Assert.Equal(HttpStatusCode.OK, (await DeactivateAsync(owner, unitId, etag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await DeactivateAsync(owner, unitId, etag)).StatusCode);
        var again = await DeactivateAsync(owner, unitId, AftersalesApi.Etag(await AftersalesApi.UnitAsync(owner, unitId)));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("DoorUnit.AlreadyInactive", await AftersalesApi.CodeOf(again));
        Assert.Equal(HttpStatusCode.NotFound, (await DeactivateAsync(owner, Guid.NewGuid(), etag)).StatusCode);
    }

    [Fact]
    public async Task S19_25_a_door_with_a_live_ticket_cannot_be_taken_out_until_the_ticket_is_finished()
    {
        var (owner, orderId, unitId, _) = await InstalledDoorAsync();
        using var _owner = owner;
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);

        var refused = await DeactivateAsync(owner, unitId, AftersalesApi.Etag(await AftersalesApi.UnitAsync(owner, unitId)));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("DoorUnit.HasLiveTicket", await AftersalesApi.CodeOf(refused));

        Assert.Equal(HttpStatusCode.OK, (await AftersalesApi.StatusAsync(owner, ticket, "done", "تم تبديل الباب بالكامل")).StatusCode);
        Assert.False((await DeactivateOkAsync(owner, unitId)).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task S19_26_a_door_put_back_in_service_loses_its_reason_and_takes_service_requests_again()
    {
        var (owner, _, unitId, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();
        var inactive = await DeactivateOkAsync(owner, unitId);

        Assert.Equal((HttpStatusCode)428, (await ReactivateAsync(owner, unitId, null)).StatusCode);
        var response = await ReactivateAsync(owner, unitId, AftersalesApi.Etag(inactive));
        var unit = await IdentityApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(unit.GetProperty("active").GetBoolean());
        Assert.Equal(JsonValueKind.Null, unit.GetProperty("inactiveReason").ValueKind);
        Assert.Equal(JsonValueKind.Null, unit.GetProperty("inactiveSince").ValueKind);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE action = 'reactivate' AND entity_id = '{unitId}'"));
        var again = await ReactivateAsync(owner, unitId, AftersalesApi.Etag(unit));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("DoorUnit.AlreadyActive", await AftersalesApi.CodeOf(again));

        var page = await IdentityApi.JsonAsync(await AftersalesApi.PublicDoorAsync(visitor, token));
        Assert.True(page.GetProperty("active").GetBoolean());
        Assert.True(page.GetProperty("canRequest").GetBoolean());
        Assert.Equal(HttpStatusCode.Created, (await AftersalesApi.PublicRequestAsync(visitor, token)).StatusCode);
    }

    [Fact]
    public async Task S19_27_the_door_list_filters_by_active_and_says_which_doors_are_in_service()
    {
        var (owner, orderId, unitId, _) = await InstalledDoorAsync(3);
        using var _owner = owner;
        await DeactivateOkAsync(owner, unitId);

        async Task<JsonElement> ListAsync(string active)
        {
            var response = await owner.GetAsync($"{AftersalesApi.DoorUnits}?orderId={orderId}{active}");
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        var all = await ListAsync(string.Empty);
        var on = await ListAsync("&active=true");
        var off = await ListAsync("&active=false");

        Assert.Equal(3, all.GetProperty("total").GetInt32());
        Assert.Equal(2, on.GetProperty("total").GetInt32());
        Assert.All(on.GetProperty("items").EnumerateArray(), i => Assert.True(i.GetProperty("active").GetBoolean()));
        Assert.Equal(unitId, AftersalesApi.IdOf(off.GetProperty("items").EnumerateArray().Single()));
        Assert.False(off.GetProperty("items")[0].GetProperty("active").GetBoolean());
    }
}
