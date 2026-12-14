using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.5 to S19.10 and S19.14: the anonymous door page and the customer's service request (no private data, tokens, one live ticket per door, the bot trap, the rate limit).</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicDoorTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    private async Task<(HttpClient Owner, Guid OrderId, string OrderNo, Guid UnitId, string Token)> InstalledDoorAsync(int qty = 2)
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, no) = await AftersalesApi.InstalledManuallyAsync(owner, products, qty);
        var unit = await AftersalesApi.FirstUnitIdAsync(owner, id);
        return (owner, id, no, unit, await AftersalesApi.TokenOfAsync(factory, unit));
    }

    [Fact]
    public async Task S19_5_the_public_page_has_no_price_no_customer_no_phone_and_no_order_number_and_is_not_cached_or_indexed()
    {
        var (owner, _, orderNo, _, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();

        var response = await AftersalesApi.PublicDoorAsync(visitor, token);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var raw = body.GetRawText();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("noindex", response.Headers.GetValues("X-Robots-Tag").Single());
        var names = AftersalesApi.PropertyNames(body).Select(n => n.ToLowerInvariant()).ToList();
        Assert.DoesNotContain(names, n => n.Contains("price", StringComparison.Ordinal) || n.Contains("customer", StringComparison.Ordinal) || n.Contains("orderno", StringComparison.Ordinal)
            || n.Contains("address", StringComparison.Ordinal) || n == "orderid" || n == "id");
        // The unit code is the one place the order number appears (as its prefix); no field of its own carries it.
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(raw, System.Text.RegularExpressions.Regex.Escape(orderNo)));
        Assert.Equal(["active", "canRequest", "code", "color", "contact", "height", "installedOn", "nextMaintenanceOn", "openTicket", "product", "warranty", "width"], body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal($"{orderNo}-1-1", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("warranty").GetProperty("active").GetBoolean());
        Assert.Equal(12, body.GetProperty("warranty").GetProperty("months").GetInt32());
        Assert.True(body.GetProperty("canRequest").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("openTicket").ValueKind);
        var customerPhone = await factory.ScalarAsync("SELECT phone FROM crm.customers ORDER BY created_at LIMIT 1");
        Assert.DoesNotContain(customerPhone.Trim(), raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S19_6_a_wrong_token_is_404_and_after_the_token_is_rotated_the_old_one_is_404_and_the_new_one_works()
    {
        var (owner, _, _, unitId, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.NotFound, (await AftersalesApi.PublicDoorAsync(visitor, new string('a', 32))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AftersalesApi.PublicDoorAsync(visitor, "not-a-token")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AftersalesApi.PublicDoorAsync(visitor, token)).StatusCode);

        var unit = await AftersalesApi.UnitAsync(owner, unitId);
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{AftersalesApi.DoorUnits}/{unitId}/rotate-token", null)).StatusCode);
        var rotated = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{AftersalesApi.DoorUnits}/{unitId}/rotate-token", AftersalesApi.Etag(unit));
        var newToken = await AftersalesApi.TokenOfAsync(factory, unitId);

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        Assert.NotEqual(token, newToken);
        Assert.EndsWith("/d/" + newToken, (await IdentityApi.JsonAsync(rotated)).GetProperty("publicUrl").GetString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await AftersalesApi.PublicDoorAsync(visitor, token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AftersalesApi.PublicDoorAsync(visitor, newToken)).StatusCode);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE action = 'rotate-token' AND entity_id = '{unitId}'"));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE after::text LIKE '%{newToken}%' OR before::text LIKE '%{token}%'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM aftersales.door_units WHERE public_token = '" + newToken + "'"));
    }

    [Fact]
    public async Task S19_7_a_valid_public_request_is_201_numbered_srv_year_00001_and_notifies_the_staff_with_aftersales_view()
    {
        var (owner, _, _, unitId, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();

        var response = await AftersalesApi.PublicRequestAsync(visitor, token);
        var body = await IdentityApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(AftersalesApi.TicketNo(1), body.GetProperty("ticketNo").GetString());
        Assert.False(body.GetProperty("existing").GetBoolean());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.service_tickets WHERE door_unit_id = '{unitId}' AND source = 'public' AND status = 'open'"));
        var ticketId = await factory.ScalarAsync("SELECT id FROM aftersales.service_tickets");
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.notifications WHERE kind = 'aftersales-request' AND audience_permission = 'aftersales.view' AND link = '/admin/aftersales?ticket={ticketId}'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'service'"));

        // The page now shows the live ticket (number, status), and still no private data.
        var page = await IdentityApi.JsonAsync(await AftersalesApi.PublicDoorAsync(visitor, token));
        Assert.Equal(AftersalesApi.TicketNo(1), page.GetProperty("openTicket").GetProperty("no").GetString());
        Assert.Equal("open", page.GetProperty("openTicket").GetProperty("status").GetString());
    }

    [Fact]
    public async Task S19_8_a_second_request_for_a_door_with_a_live_ticket_is_200_existing_with_the_same_number_and_makes_no_new_ticket()
    {
        var (owner, _, _, _, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();
        var first = await IdentityApi.JsonAsync(await AftersalesApi.PublicRequestAsync(visitor, token));

        var second = await AftersalesApi.PublicRequestAsync(visitor, token, description: "المشكلة تفاقمت اليوم وصار الباب لا يُفتح أبداً.");
        var body = await IdentityApi.JsonAsync(second);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True(body.GetProperty("existing").GetBoolean());
        Assert.Equal(first.GetProperty("ticketNo").GetString(), body.GetProperty("ticketNo").GetString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM aftersales.service_tickets"));
        Assert.Contains("تفاقمت", await factory.ScalarAsync("SELECT staff_note FROM aftersales.service_tickets"), StringComparison.Ordinal);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'aftersales-request'"));
    }

    [Fact]
    public async Task S19_9_a_filled_trap_field_is_204_and_nothing_is_saved()
    {
        var (owner, _, _, _, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();

        var response = await AftersalesApi.PublicRequestAsync(visitor, token, website: "https://spam.example");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM aftersales.service_tickets"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'aftersales-request'"));
    }

    [Fact]
    public async Task S19_10_the_eleventh_public_request_in_a_minute_from_one_address_is_429()
    {
        var (owner, _, _, _, token) = await InstalledDoorAsync();
        using var _owner = owner;
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:PublicWrite:Tokens", "10").UseSetting("RateLimiting:PublicWrite:PerMinute", "10"));
        using var visitor = factory.CreateBareClient(limited);
        var codes = new List<HttpStatusCode>();

        for (var i = 0; i < 11; i++)
        {
            codes.Add((await AftersalesApi.PublicRequestAsync(visitor, token)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Created, codes[0]);
        Assert.All(codes.Skip(1).Take(9), c => Assert.Equal(HttpStatusCode.OK, c));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[10]);
    }

    [Fact]
    public async Task S19_7b_an_invalid_request_is_400_with_the_failed_rules_and_makes_no_ticket()
    {
        var (owner, _, _, _, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();

        var response = await AftersalesApi.PublicRequestAsync(visitor, token, name: "ع", phone: "12", description: "قصير");
        var problem = await IdentityApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("ServiceTicket.Invalid", problem.GetProperty("code").GetString());
        Assert.Equal(["name", "phone", "description"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM aftersales.service_tickets"));
        Assert.Equal(HttpStatusCode.NotFound, (await AftersalesApi.PublicRequestAsync(visitor, new string('b', 32))).StatusCode);
    }

    [Fact]
    public async Task S19_14_a_request_for_a_door_of_a_cancelled_order_is_409_while_the_page_still_works_and_says_it_cannot_request()
    {
        var (owner, orderId, _, _, token) = await InstalledDoorAsync();
        using var _owner = owner;
        using var visitor = factory.CreateBareClient();
        var order = await OrdersApi.GetAsync(owner, orderId);
        Assert.Equal(HttpStatusCode.OK, (await OrdersApi.CancelAsync(owner, orderId, OrdersApi.Etag(order))).StatusCode);

        var page = await AftersalesApi.PublicDoorAsync(visitor, token);
        var request = await AftersalesApi.PublicRequestAsync(visitor, token);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.False((await IdentityApi.JsonAsync(page)).GetProperty("canRequest").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, request.StatusCode);
        Assert.Equal("DoorUnit.OrderCancelled", await AftersalesApi.CodeOf(request));
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{orderId}'"));
    }
}
