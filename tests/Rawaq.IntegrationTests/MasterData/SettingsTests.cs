using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>S02.12 to S02.14: size rules with failedRules, the production calendar and the eta tag, and the shared document version.</summary>
[Collection(ApiCollection.Name)]
public sealed class SettingsTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static object Sizes(int minW = 60, int maxW = 120, int minH = 180, int maxH = 260, params (int W, int H)[] presets) => new
    {
        sizes = new { minW, maxW, minH, maxH },
        presets = presets.Select(p => new { w = p.W, h = p.H }).ToArray(),
    };
    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string> CodeOf(HttpResponseMessage response) => (await ProblemAsync(response)).GetProperty("code").GetString()!;

    private static async Task<string[]> FailedRulesAsync(HttpResponseMessage response) =>
        [.. (await ProblemAsync(response)).GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!)];


    [Fact]
    public async Task The_settings_document_has_the_documented_shape_and_an_etag_and_any_user_can_read_it()
    {
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");

        var response = await viewer.GetAsync("/api/v1/settings");
        var settings = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
        Assert.Equal(response.Headers.ETag!.Tag.Trim('"'), settings.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(120, settings.GetProperty("sizes").GetProperty("maxW").GetInt32());
        Assert.Equal(5, settings.GetProperty("presets").GetArrayLength());
        Assert.Equal(80, settings.GetProperty("presets")[0].GetProperty("w").GetInt32());
        Assert.Equal("+965 2290 0000", settings.GetProperty("contact").GetProperty("phone").GetString());
        Assert.Equal(8m, settings.GetProperty("production").GetProperty("hoursPerDay").GetDecimal());
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateBareClient().GetAsync("/api/v1/settings")).StatusCode);
    }

    [Fact]
    public async Task S02_12_a_minimum_not_below_the_maximum_fails_with_the_order_rule_and_a_preset_outside_the_limits_with_the_preset_rule()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);

        var order = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/sizes", etag, Sizes(minW: 120, maxW: 120));
        var preset = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/sizes", etag, Sizes(presets: (200, 200)));
        var range = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/sizes", etag, Sizes(minW: 0));
        var count = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/sizes", etag, Sizes(presets: Enumerable.Repeat((90, 210), 21).ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, order.StatusCode);
        Assert.Equal("Settings.SizesInvalid", await CodeOf(order));
        Assert.Equal(["order"], await FailedRulesAsync(order));
        Assert.Equal(["preset"], await FailedRulesAsync(preset));
        Assert.Equal(["range"], await FailedRulesAsync(range));
        Assert.Equal(["count"], await FailedRulesAsync(count));
    }

    [Fact]
    public async Task S02_12_valid_sizes_are_saved_with_a_new_version_and_show_in_the_public_bundle()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/sizes", etag, Sizes(70, 110, 190, 250, (80, 200), (100, 210)));
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(etag, response.Headers.ETag!.ToString());
        Assert.Equal(110, saved.GetProperty("sizes").GetProperty("maxW").GetInt32());
        Assert.Equal(2, saved.GetProperty("presets").GetArrayLength());
        var bundle = await MasterDataApi.BundleAsync(factory.CreateBareClient());
        Assert.Equal(70, bundle.GetProperty("settings").GetProperty("sizes").GetProperty("minW").GetInt32());
        Assert.Equal(2, bundle.GetProperty("settings").GetProperty("presets").GetArrayLength());
    }

    [Fact]
    public async Task S02_13_working_days_with_a_repeat_are_400_and_a_valid_change_drops_the_eta_tag()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var cache = factory.Services.GetRequiredService<ICacheService>();
        var etag = await MasterDataApi.SettingsEtagAsync(owner);
        var runs = 0;
        async Task<int> ReadEtaAsync() => await cache.GetOrSetAsync("probe:eta", _ => Task.FromResult(++runs), ["eta"]);
        await ReadEtaAsync();
        await ReadEtaAsync();
        Assert.Equal(1, runs);

        var repeated = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0, 1, 1 }, hoursPerDay = 8 });
        var outOfRange = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0, 7 }, hoursPerDay = 8 });
        var noDays = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = Array.Empty<int>(), hoursPerDay = 8 });
        var hours = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0 }, hoursPerDay = 25 });
        await ReadEtaAsync();
        Assert.Equal(1, runs);

        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 6, 0, 1, 2, 3 }, hoursPerDay = 9.5 });
        var saved = await ok.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);
        Assert.Equal("Settings.ProductionInvalid", await CodeOf(repeated));
        Assert.Equal(["days"], await FailedRulesAsync(repeated));
        Assert.Equal(["days"], await FailedRulesAsync(outOfRange));
        Assert.Equal(["days"], await FailedRulesAsync(noDays));
        Assert.Equal(["hours"], await FailedRulesAsync(hours));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal([0, 1, 2, 3, 6], saved.GetProperty("production").GetProperty("workingDays").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(9.5m, saved.GetProperty("production").GetProperty("hoursPerDay").GetDecimal());
        await ReadEtaAsync();
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task S02_14_two_edits_with_the_same_etag_the_second_is_412_whichever_page_it_comes_from()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);

        var sizes = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/sizes", etag, Sizes(presets: (90, 210)));
        var contact = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/contact", etag,
            new { phone = "+965 1111 2222", whatsapp = "96511112222", email = "a@b.example" });
        var production = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0 }, hoursPerDay = 8 });
        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/contact", null,
            new { phone = "+965 1111 2222", whatsapp = "96511112222", email = "a@b.example" });

        Assert.Equal(HttpStatusCode.OK, sizes.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, contact.StatusCode);
        Assert.Equal("Concurrency.Stale", await CodeOf(contact));
        Assert.Equal(HttpStatusCode.PreconditionFailed, production.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
    }

    [Fact]
    public async Task The_contact_rules_name_the_failed_fields_and_a_valid_contact_is_saved()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/contact", etag, new { phone = "12", whatsapp = "+96511112222", email = "nope" });
        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/contact", etag,
            new { phone = "+965 1111 2222", whatsapp = "96511112222", email = "Info@Rawaq.example" });

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Settings.ContactInvalid", await CodeOf(bad));
        Assert.Equal(["phone", "whatsapp", "email"], await FailedRulesAsync(bad));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("96511112222", (await MasterDataApi.SettingsAsync(owner)).GetProperty("contact").GetProperty("whatsapp").GetString());
    }

    [Fact]
    public async Task Only_setup_edit_can_change_the_settings_and_the_reader_sees_the_new_values_at_once()
    {
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await MasterDataApi.SettingsEtagAsync(owner);
        await using var scope = factory.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IMasterDataReader>();
        Assert.Equal(8m, (await reader.GetSettingsAsync()).Production.HoursPerDay);

        var denied = await IdentityApi.SendAsync(viewer, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0 }, hoursPerDay = 8 });
        await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0, 1 }, hoursPerDay = 7 });

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var settings = await reader.GetSettingsAsync();
        Assert.Equal(7m, settings.Production.HoursPerDay);
        Assert.Equal([0, 1], settings.Production.WorkingDays);
        Assert.Equal(2, (await reader.GetLookupsAsync("door-type")).Count);
        Assert.Empty(await reader.GetLookupsAsync("nope"));
    }
}
