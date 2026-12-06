using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>S02.1 to S02.4: the anonymous bundle, its ETag and 304 (no SQL), a change visible on another instance, and the live change event.</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicBundleTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S02_1_the_anonymous_bundle_has_nine_kinds_with_fifty_items_six_projects_and_the_settings()
    {
        using var anonymous = factory.CreateBareClient();

        var response = await anonymous.GetAsync(MasterDataApi.Bundle);
        var bundle = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("\"h-", response.Headers.ETag!.Tag, StringComparison.Ordinal);
        Assert.Equal("public, max-age=60, stale-while-revalidate=600", response.Headers.CacheControl!.ToString());

        var lookups = bundle.GetProperty("lookups");
        string[] kinds = ["door-type", "door-family", "door-color", "accessory", "customer-type", "stock-category", "defect-category", "check-item", "sector"];
        Assert.Equal(kinds, lookups.EnumerateObject().Select(p => p.Name));
        Assert.Equal([2, 8, 6, 5, 4, 6, 5, 10, 4], kinds.Select(k => lookups.GetProperty(k).GetArrayLength()));
        Assert.Equal(50, lookups.EnumerateObject().Sum(p => p.Value.GetArrayLength()));
        Assert.Equal(6, bundle.GetProperty("projects").GetArrayLength());

        var settings = bundle.GetProperty("settings");
        Assert.Equal(60, settings.GetProperty("sizes").GetProperty("minW").GetInt32());
        Assert.Equal(260, settings.GetProperty("sizes").GetProperty("maxH").GetInt32());
        Assert.Equal(5, settings.GetProperty("presets").GetArrayLength());
        Assert.Equal("96522900000", settings.GetProperty("contact").GetProperty("whatsapp").GetString());
        Assert.Equal([0, 1, 2, 3, 4], settings.GetProperty("production").GetProperty("workingDays").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(8m, settings.GetProperty("production").GetProperty("hoursPerDay").GetDecimal());
    }

    [Fact]
    public async Task S02_1_bundle_items_have_the_front_end_shape_with_only_the_fields_of_their_kind()
    {
        using var anonymous = factory.CreateBareClient();
        var bundle = await MasterDataApi.BundleAsync(anonymous);

        var walnut = MasterDataApi.BundleItem(bundle, "door-color", "walnut");
        Assert.Equal("جوزي", walnut.GetProperty("ar").GetString());
        Assert.Equal("Walnut", walnut.GetProperty("en").GetString());
        Assert.Equal("#6b4a32", walnut.GetProperty("hex").GetString());
        Assert.True(walnut.GetProperty("active").GetBoolean());
        Assert.Equal(4, walnut.GetProperty("order").GetInt32());
        Assert.False(walnut.TryGetProperty("price", out _));

        var glass = MasterDataApi.BundleItem(bundle, "accessory", "glass");
        Assert.Equal(35m, glass.GetProperty("price").GetDecimal());
        Assert.Equal("glass", glass.GetProperty("accKind").GetString());
        Assert.True(glass.GetProperty("glassOnly").GetBoolean());
        Assert.False(glass.GetProperty("defaultOn").GetBoolean());

        Assert.Equal("WPVC", MasterDataApi.BundleItem(bundle, "door-type", "WPVC").GetProperty("material").GetString());
        Assert.Equal("WPC", MasterDataApi.BundleItem(bundle, "door-type", "WPVC").GetProperty("ar").GetString());
        Assert.Equal("luxury", MasterDataApi.BundleItem(bundle, "door-family", "luxury").GetProperty("shape").GetString());

        var check = MasterDataApi.BundleItem(bundle, "check-item", "wpc-core");
        Assert.Equal("surface", check.GetProperty("category").GetString());
        Assert.Equal(["WPVC"], check.GetProperty("types").EnumerateArray().Select(t => t.GetString()));
        Assert.Empty(MasterDataApi.BundleItem(bundle, "check-item", "dim-size").GetProperty("types").EnumerateArray());

        var villas = MasterDataApi.BundleItem(bundle, "sector", "villas");
        Assert.Equal("villa", villas.GetProperty("icon").GetString());
        Assert.Equal("الفلل والمنازل", villas.GetProperty("ar").GetString());
        Assert.False(string.IsNullOrEmpty(villas.GetProperty("descAr").GetString()));

        var project = bundle.GetProperty("projects")[0];
        Assert.Equal("فيلا القرين", project.GetProperty("ar").GetString());
        Assert.Equal("Al-Qurain Villa", project.GetProperty("en").GetString());
        Assert.Equal("villas", project.GetProperty("sector").GetString());
        Assert.Equal("luxury", project.GetProperty("family").GetString());
        Assert.Equal("walnut", project.GetProperty("color").GetString());
        Assert.Equal(24, project.GetProperty("doors").GetInt32());
        Assert.True(project.TryGetProperty("id", out _));
        Assert.False(project.TryGetProperty("active", out _));
    }

    [Fact]
    public async Task S02_2_a_repeat_with_if_none_match_is_304_and_sends_no_sql()
    {
        using var anonymous = factory.CreateBareClient();
        var first = await anonymous.GetAsync(MasterDataApi.Bundle);
        var etag = first.Headers.ETag!.ToString();
        var before = factory.Sql.Count;

        var request = new HttpRequestMessage(HttpMethod.Get, MasterDataApi.Bundle);
        request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        var second = await anonymous.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal(etag, second.Headers.ETag!.ToString());
        Assert.Equal(before, factory.Sql.Count);

        var plain = await anonymous.GetAsync(MasterDataApi.Bundle);
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.Equal(before, factory.Sql.Count);
    }

    [Fact]
    public async Task S02_2_a_non_matching_etag_gets_the_full_bundle()
    {
        using var anonymous = factory.CreateBareClient();
        var request = new HttpRequestMessage(HttpMethod.Get, MasterDataApi.Bundle);
        request.Headers.TryAddWithoutValidation("If-None-Match", "\"h-000000000000000000000000\"");

        var response = await anonymous.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task S02_3_editing_a_colour_changes_the_bundle_and_its_etag_on_the_same_instance_and_on_another_one()
    {
        await using var hostB = factory.CreateHost();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymousA = factory.CreateBareClient();
        using var anonymousB = factory.CreateBareClient(hostB);

        var beforeA = await anonymousA.GetAsync(MasterDataApi.Bundle);
        var beforeB = await anonymousB.GetAsync(MasterDataApi.Bundle);
        Assert.Equal(beforeA.Headers.ETag, beforeB.Headers.ETag);
        await Task.Delay(300);

        var walnut = await MasterDataApi.LookupAsync(owner, "door-color", "walnut");
        var updated = await MasterDataApi.UpdateLookupAsync(owner, walnut, ("hex", "#123456"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var afterA = await anonymousA.GetAsync(MasterDataApi.Bundle);
        Assert.NotEqual(beforeA.Headers.ETag, afterA.Headers.ETag);
        Assert.Equal("#123456", MasterDataApi.BundleItem(await afterA.Content.ReadFromJsonAsync<JsonElement>(), "door-color", "walnut").GetProperty("hex").GetString());

        var watch = System.Diagnostics.Stopwatch.StartNew();
        string? seenOnB = null;
        while (watch.Elapsed < TimeSpan.FromSeconds(2))
        {
            var bundle = await MasterDataApi.BundleAsync(anonymousB);
            seenOnB = MasterDataApi.BundleItem(bundle, "door-color", "walnut").GetProperty("hex").GetString();
            if (seenOnB == "#123456")
            {
                break;
            }

            await Task.Delay(50);
        }

        Assert.Equal("#123456", seenOnB);
    }

    [Fact]
    public async Task S02_4_a_signed_in_viewer_receives_the_lookups_change_event()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");
        await using var stream = await SseClient.ConnectAsync(viewer);
        var oak = await MasterDataApi.LookupAsync(owner, "door-color", "oak");

        var updated = await MasterDataApi.UpdateLookupAsync(owner, oak, ("nameAr", "بلوط فاتح"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        await factory.DrainOutboxAsync();

        var change = await stream.NextOfTypeAsync("change");
        Assert.Equal("lookups", change.Json.GetProperty("topic").GetString());
        Assert.Equal(oak.GetProperty("id").GetString(), change.Json.GetProperty("id").GetString());
        Assert.Equal("updated", change.Json.GetProperty("action").GetString());
    }
}
