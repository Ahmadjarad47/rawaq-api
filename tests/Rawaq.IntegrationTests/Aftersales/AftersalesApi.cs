using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>HTTP and database helpers so the part 19 scenarios read like the spec.</summary>
public static class AftersalesApi
{
    public const string DoorUnits = "/api/v1/door-units";
    public const string Tickets = "/api/v1/service-tickets";

    public static string Year() => OrdersApi.Today()[..4];

    public static string TicketNo(int n) => $"SRV-{Year()}-{n:D5}";

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    public static async Task<string> CodeOf(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    /// <summary>
    /// Starts an after-sales scenario from nothing: the orders reset (which removes door units and tickets through the foreign keys), the service counter gone, the settings and the family warranties back to the
    /// defaults, the messaging tables empty and every team active.
    /// </summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await factory.ResetOrdersAsync();
        await factory.ExecuteAsync(
            """
            DELETE FROM numbering.counters WHERE scope = 'service';
            UPDATE masterdata.settings SET warranty_default_months = 12, maintenance_interval_months = 12;
            UPDATE masterdata.lookups SET warranty_months = NULL WHERE warranty_months IS NOT NULL;
            UPDATE operations.teams SET active = true;
            """);
        await factory.ResetMessagingAsync();
    }

    /// <summary>A new order with one line per quantity (the plain PVC door, then the modern one), moved to stage 4, ready to be installed.</summary>
    public static async Task<(Guid Id, string No)> OrderAtDeliveredAsync(HttpClient owner, ProductRefs products, params int[] quantities)
    {
        var lines = quantities.Select((qty, i) => (object)OrdersApi.Item(i % 2 == 0 ? products.Plain : products.Modern, qty, 50m, i % 2 == 0 ? "white" : "black")).ToArray();
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), lines));
        var response = await OrdersApi.StageAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 4);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (OrdersApi.IdOf(order), order.GetProperty("no").GetString()!);
    }

    /// <summary>An order installed the normal way: an installation job of the first installation team, done.</summary>
    public static async Task<(Guid Id, string No, Guid TeamId)> InstalledByJobAsync(ApiFactory factory, HttpClient owner, ProductRefs products, params int[] quantities)
    {
        var (id, no) = await OrderAtDeliveredAsync(owner, products, quantities);
        var team = await OperationsApi.TeamAsync(factory, "installation");
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, team, OperationsApi.WorkDay(1)));
        var done = await OperationsApi.StatusAsync(owner, job, "done");
        Assert.True(done.IsSuccessStatusCode, await done.Content.ReadAsStringAsync());
        return (id, no, team);
    }

    /// <summary>An order moved to stage 5 by hand (no job).</summary>
    public static async Task<(Guid Id, string No)> InstalledManuallyAsync(HttpClient owner, ProductRefs products, params int[] quantities)
    {
        var (id, no) = await OrderAtDeliveredAsync(owner, products, quantities);
        var response = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), 5);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (id, no);
    }

    public static async Task<JsonElement> UnitsOfAsync(HttpClient client, Guid orderId)
    {
        var response = await client.GetAsync($"{DoorUnits}?orderId={orderId}&pageSize=200");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> UnitAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{DoorUnits}/{id}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<Guid> FirstUnitIdAsync(HttpClient client, Guid orderId) => IdOf((await UnitsOfAsync(client, orderId)).GetProperty("items")[0]);

    public static Task<string> TokenOfAsync(ApiFactory factory, Guid unitId) => factory.ScalarAsync($"SELECT public_token FROM aftersales.door_units WHERE id = '{unitId}'");

    public static Task<HttpResponseMessage> PublicDoorAsync(HttpClient client, string token) => client.GetAsync($"/api/v1/public/doors/{token}");

    public static Task<HttpResponseMessage> PublicRequestAsync(HttpClient client, string token, string? name = "منى الحربي", string? phone = "+965 9900 1122", string? description = "الباب يحتك بالأرضية ويصدر صوتاً.", string? website = null) =>
        client.PostAsJsonAsync($"/api/v1/public/doors/{token}/service-requests", new { name, phone, description, website });

    public static Task<HttpResponseMessage> CreateTicketAsync(HttpClient client, Guid orderId, Guid? unitId = null, string? description = "الباب لا يُغلق بشكل صحيح.", string? name = null, string? phone = null) =>
        client.PostAsJsonAsync(Tickets, new { orderId, doorUnitId = unitId, contactName = name, contactPhone = phone, description });

    public static async Task<JsonElement> CreateTicketOkAsync(HttpClient client, Guid orderId, Guid? unitId = null, string? description = "الباب لا يُغلق بشكل صحيح.")
    {
        var response = await CreateTicketAsync(client, orderId, unitId, description);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> TicketAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Tickets}/{id}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> ScheduleAsync(HttpClient client, JsonElement ticket, string date, string window = "am", Guid? teamId = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Tickets}/{IdOf(ticket)}/schedule", Etag(ticket), new { visitDate = date, visitWindow = window, teamId });

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, JsonElement ticket, string status, string? note = null, decimal? charge = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Tickets}/{IdOf(ticket)}/status", Etag(ticket), new { status, resolutionNote = note, chargeAmount = charge });

    public static Task<HttpResponseMessage> UpdateTicketAsync(HttpClient client, JsonElement ticket, bool inWarranty, decimal? charge = null, string? staffNote = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"{Tickets}/{IdOf(ticket)}", Etag(ticket), new
        {
            contactName = ticket.GetProperty("contactName").GetString(),
            contactPhone = ticket.GetProperty("contactPhone").GetString(),
            description = ticket.GetProperty("description").GetString(),
            inWarranty,
            chargeAmount = charge,
            staffNote,
        });

    /// <summary>Makes the warranty of a door end in the past (the install day 400 days ago, 12 months).</summary>
    public static async Task ExpireWarrantyAsync(HttpClient owner, Guid unitId)
    {
        var unit = await UnitAsync(owner, unitId);
        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{DoorUnits}/{unitId}", Etag(unit), new { installedOn = OrdersApi.DaysFromToday(-400), warrantyMonths = 12, nextMaintenanceOn = (string?)null });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>A client of a bare user with exactly the permissions given.</summary>
    public static HttpClient ClientWith(ApiFactory factory, params string[] permissions)
    {
        var id = Guid.CreateVersion7();
        foreach (var permission in permissions)
        {
            factory.Permissions.Grant(id, permission);
        }

        return factory.ClientFor(id);
    }

    /// <summary>Every property name in a JSON document, at any depth.</summary>
    public static IEnumerable<string> PropertyNames(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    yield return property.Name;
                    foreach (var inner in PropertyNames(property.Value))
                    {
                        yield return inner;
                    }
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    foreach (var inner in PropertyNames(item))
                    {
                        yield return inner;
                    }
                }

                break;
        }
    }
}
