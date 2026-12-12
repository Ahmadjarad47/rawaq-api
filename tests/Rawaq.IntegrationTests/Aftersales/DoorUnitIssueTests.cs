using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.1 to S19.4: door units are issued when an order reaches the Installed stage, by whichever road, once, with the right team, day and warranty.</summary>
[Collection(ApiCollection.Name)]
public sealed class DoorUnitIssueTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    [Fact]
    public async Task S19_1_an_installation_job_done_on_an_order_of_two_lines_makes_five_units_with_unique_codes_tokens_and_the_job_team()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var (id, no, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2, 3);

        var units = (await AftersalesApi.UnitsOfAsync(owner, id)).GetProperty("items");
        Assert.Equal(5, units.GetArrayLength());
        var codes = units.EnumerateArray().Select(u => u.GetProperty("code").GetString()!).Order().ToArray();
        Assert.Equal([$"{no}-1-1", $"{no}-1-2", $"{no}-2-1", $"{no}-2-2", $"{no}-2-3"], codes);
        Assert.Equal(5, await factory.CountAsync($"SELECT count(DISTINCT public_token) FROM aftersales.door_units WHERE order_id = '{id}'"));
        Assert.Equal(5, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND public_token ~ '^[0-9a-f]{{32}}$'"));
        Assert.Equal(5, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND installed_by_team_id = '{team}'"));
        Assert.Equal(5, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND installed_on = '{OrdersApi.Today()}'"));
        Assert.Equal(5, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND product_name_ar <> '' AND family <> ''"));
    }

    [Fact]
    public async Task S19_2_moving_the_order_to_stage_5_by_hand_makes_units_installed_today_with_no_team()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 3);

        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND installed_on = '{OrdersApi.Today()}' AND installed_by_team_id IS NULL"));
    }

    [Fact]
    public async Task S19_3_going_back_to_stage_4_and_forward_again_adds_no_duplicates_and_keeps_the_units()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 2, 1);
        var tokens = await factory.ScalarAsync($"SELECT string_agg(public_token, ',' ORDER BY code) FROM aftersales.door_units WHERE order_id = '{id}'");

        Assert.True((await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), 4)).IsSuccessStatusCode);
        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}'"));
        Assert.True((await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), 5)).IsSuccessStatusCode);

        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}'"));
        Assert.Equal(tokens, await factory.ScalarAsync($"SELECT string_agg(public_token, ',' ORDER BY code) FROM aftersales.door_units WHERE order_id = '{id}'"));
    }

    [Fact]
    public async Task S19_4_a_family_with_60_months_gives_a_60_month_warranty_and_a_family_without_gives_the_default_12()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var plainFamily = await factory.ScalarAsync("SELECT family FROM catalog.products WHERE slug = 'pvc-plain-door'");
        var modernFamily = await factory.ScalarAsync("SELECT family FROM catalog.products WHERE slug = 'wpc-modern-door'");
        Assert.NotEqual(plainFamily, modernFamily);
        await factory.ExecuteAsync($"UPDATE masterdata.lookups SET warranty_months = 60 WHERE kind = 'door-family' AND code = '{plainFamily}'");

        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1, 1);

        Assert.Equal(60, await factory.CountAsync($"SELECT warranty_months FROM aftersales.door_units WHERE order_id = '{id}' AND line_no = 1"));
        Assert.Equal(12, await factory.CountAsync($"SELECT warranty_months FROM aftersales.door_units WHERE order_id = '{id}' AND line_no = 2"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND line_no = 1 AND warranty_ends_on = installed_on + interval '60 months'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND line_no = 2 AND next_maintenance_on = installed_on + interval '12 months'"));
    }

    [Fact]
    public async Task The_default_warranty_and_the_maintenance_interval_come_from_the_settings_and_an_interval_of_zero_switches_the_reminder_off()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var settings = await owner.GetAsync("/api/v1/settings");
        var body = await IdentityApi.JsonAsync(settings);
        Assert.Equal(12, body.GetProperty("aftersales").GetProperty("warrantyDefaultMonths").GetInt32());
        Assert.Equal(12, body.GetProperty("aftersales").GetProperty("maintenanceIntervalMonths").GetInt32());
        var etag = settings.Headers.ETag!.ToString();

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/aftersales", etag, new { warrantyDefaultMonths = 121, maintenanceIntervalMonths = -1 });
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Settings.AftersalesInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["warrantyDefaultMonths", "maintenanceIntervalMonths"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/aftersales", null, new { warrantyDefaultMonths = 24, maintenanceIntervalMonths = 0 })).StatusCode);

        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/aftersales", etag, new { warrantyDefaultMonths = 24, maintenanceIntervalMonths = 0 });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(24, (await IdentityApi.JsonAsync(ok)).GetProperty("aftersales").GetProperty("warrantyDefaultMonths").GetInt32());

        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND warranty_months = 24 AND next_maintenance_on IS NULL"));
    }

    [Fact]
    public async Task A_door_family_lookup_takes_and_returns_the_warranty_months_and_refuses_121()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var list = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/lookups?kind=door-family"));
        var family = list[0];
        var body = new Dictionary<string, object?>
        {
            ["kind"] = "door-family",
            ["code"] = family.GetProperty("code").GetString(),
            ["nameAr"] = family.GetProperty("nameAr").GetString(),
            ["nameEn"] = family.GetProperty("nameEn").GetString(),
            ["active"] = true,
            ["order"] = family.GetProperty("order").GetInt32(),
            ["shape"] = family.GetProperty("shape").GetString(),
            ["warrantyMonths"] = 60,
        };
        var url = $"/api/v1/lookups/{family.GetProperty("id").GetGuid()}";

        var updated = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, $"\"{family.GetProperty("version").GetUInt32()}\"", body);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var response = await IdentityApi.JsonAsync(updated);
        Assert.Equal(60, response.GetProperty("warrantyMonths").GetInt32());

        body["warrantyMonths"] = 121;
        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, updated.Headers.ETag!.ToString(), body);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("Lookup.WarrantyInvalid", await AftersalesApi.CodeOf(refused));
    }

    [Fact]
    public async Task S19_22_deleting_a_team_that_installed_doors_is_409_in_use_with_the_door_units_source()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (_, _, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2);

        var current = await owner.GetAsync($"/api/v1/teams/{team}");
        var response = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/teams/{team}", current.Headers.ETag!.ToString());

        var problem = await IdentityApi.JsonAsync(response);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Team.InUse", problem.GetProperty("code").GetString());
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "door-units" && u.GetProperty("n").GetInt32() == 2);
    }

    [Fact]
    public async Task The_order_shows_a_summary_of_its_doors_and_the_list_filters_by_code_customer_and_warranty()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, no) = await AftersalesApi.InstalledManuallyAsync(owner, products, 2);
        var unit = await AftersalesApi.FirstUnitIdAsync(owner, id);
        await AftersalesApi.CreateTicketOkAsync(owner, id, unit);

        var summary = (await OrdersApi.GetAsync(owner, id)).GetProperty("doorUnits");
        Assert.Equal(2, summary.GetProperty("count").GetInt32());
        Assert.Equal(1, summary.GetProperty("openTickets").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, summary.GetProperty("warrantyEndsOn").ValueKind);

        var byCode = await IdentityApi.JsonAsync(await owner.GetAsync($"{AftersalesApi.DoorUnits}?q={no}-1-2"));
        Assert.Equal(1, byCode.GetProperty("total").GetInt32());
        Assert.Equal(2, (await IdentityApi.JsonAsync(await owner.GetAsync($"{AftersalesApi.DoorUnits}?orderId={id}&warranty=active"))).GetProperty("total").GetInt32());
        Assert.Equal(0, (await IdentityApi.JsonAsync(await owner.GetAsync($"{AftersalesApi.DoorUnits}?orderId={id}&warranty=expired"))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{AftersalesApi.DoorUnits}?warranty=maybe")).StatusCode);
    }

    [Fact]
    public async Task A_door_can_be_corrected_with_if_match_and_the_end_of_the_warranty_follows_and_bad_values_list_their_rules()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var unit = await AftersalesApi.UnitAsync(owner, await AftersalesApi.FirstUnitIdAsync(owner, id));
        var url = $"{AftersalesApi.DoorUnits}/{AftersalesApi.IdOf(unit)}";

        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, AftersalesApi.Etag(unit), new { installedOn = "2026-01-10", warrantyMonths = 18, nextMaintenanceOn = "2027-01-10" });
        var body = await IdentityApi.JsonAsync(ok);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("2027-07-10", body.GetProperty("warrantyEndsOn").GetString());
        Assert.Equal("2027-01-10", body.GetProperty("nextMaintenanceOn").GetString());

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, ok.Headers.ETag!.ToString(), new { installedOn = OrdersApi.DaysFromToday(5), warrantyMonths = 130, nextMaintenanceOn = "2020-01-01" });
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("DoorUnit.Invalid", problem.GetProperty("code").GetString());
        Assert.Equal(["installedOn", "warrantyMonths", "nextMaintenanceOn"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Put, url, null, new { installedOn = "2026-01-10", warrantyMonths = 18 })).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await IdentityApi.SendAsync(owner, HttpMethod.Put, url, AftersalesApi.Etag(unit), new { installedOn = "2026-01-10", warrantyMonths = 18 })).StatusCode);
    }
}
