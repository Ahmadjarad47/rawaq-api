using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Domain.Inventory;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;
using static Rawaq.IntegrationTests.Insights.InsightsApi;

namespace Rawaq.IntegrationTests.Insights;

/// <summary>Spec 09 S9.11 to S9.16 and S9.18: the public ETA snapshot is sanitized, mirrors the front end <c>buildSnapshot</c>, follows the data and is cached once.</summary>
[Collection(ApiCollection.Name)]
public sealed class EtaSnapshotTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/public/eta-snapshot";

    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => factory.ResetMasterDataAsync();

    [Fact]
    public async Task S9_11_the_snapshot_is_public_and_carries_no_price_cost_name_customer_or_order_number()
    {
        using var anonymous = factory.CreateBareClient();

        var response = await anonymous.GetAsync(Url);
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        foreach (var forbidden in new[] { "cost", "price", "name", "customer", "ORD-", "unit" })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(["today", "stock", "minStock", "openOrdersLoad", "stations", "minutesPerDoor", "workingDays", "hoursPerDay", "planning", "leadDays", "boms"], JsonDocument.Parse(text).RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal("public, max-age=30", response.Headers.CacheControl!.ToString());
        Assert.Equal(Today(), JsonDocument.Parse(text).RootElement.GetProperty("today").GetString());
    }

    [Fact]
    public async Task S9_12_the_seed_snapshot_has_the_tracked_materials_only()
    {
        using var anonymous = factory.CreateBareClient();

        var snapshot = await GetAsync(anonymous, Url);

        var stock = snapshot.GetProperty("stock");
        Assert.Equal(0, stock.GetProperty("film_walnut").GetDecimal());
        Assert.Equal(500, snapshot.GetProperty("minStock").GetProperty("profile_grey").GetDecimal());
        // Part 12 (R5): the three seeded items with no material key are in BOMs of active products, so they are tracked under their ids.
        Assert.Equal(MaterialKeys.All.Count + 3, stock.EnumerateObject().Count());
        Assert.Equal(MaterialKeys.All.Order(), stock.EnumerateObject().Select(p => p.Name).Where(n => !Guid.TryParse(n, out _)).Order());
        Assert.Equal(stock.EnumerateObject().Select(p => p.Name).Order(), snapshot.GetProperty("minStock").EnumerateObject().Select(p => p.Name).Order());
        foreach (var key in MaterialKeys.All)
        {
            var qty = await factory.ScalarAsync($"SELECT qty FROM inventory.stock_items WHERE material_key = '{key}' AND active");
            Assert.Equal(decimal.Parse(qty, CultureInfo.InvariantCulture), stock.GetProperty(key).GetDecimal());
        }
    }

    [Fact]
    public async Task S9_12_an_inactive_item_and_an_item_outside_every_active_bom_without_a_material_key_are_not_tracked()
    {
        using var anonymous = factory.CreateBareClient();
        await factory.ExecuteAsync("UPDATE inventory.stock_items SET active = false WHERE material_key = 'glass'");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["stock", "eta"]);

        var snapshot = await GetAsync(anonymous, Url);

        Assert.False(snapshot.GetProperty("stock").TryGetProperty("glass", out _));
        Assert.False(snapshot.GetProperty("minStock").TryGetProperty("glass", out _));
        Assert.Equal(13, snapshot.GetProperty("stock").EnumerateObject().Count());
        Assert.Equal(
            await factory.CountAsync("SELECT count(*) FROM inventory.stock_items i WHERE i.active AND (i.material_key IS NOT NULL OR EXISTS (SELECT 1 FROM catalog.bom_lines l WHERE l.stock_item_id = i.id))"),
            snapshot.GetProperty("stock").EnumerateObject().Count());
    }

    [Fact]
    public async Task S9_13_the_open_load_is_the_stage_zero_doors_plus_half_the_stage_one_doors_rounded()
    {
        using var anonymous = factory.CreateBareClient();
        var orders = await OrdersAsync(factory);
        var load = orders.Where(o => o.Active).Sum(o => o.Stage == 0 ? o.Doors : o.Stage == 1 ? o.Doors * 0.5 : 0);

        var snapshot = await GetAsync(anonymous, Url);

        Assert.True(load > 0);
        Assert.Equal((int)Math.Round(load, MidpointRounding.AwayFromZero), snapshot.GetProperty("openOrdersLoad").GetInt32());
    }

    [Fact]
    public async Task S9_13_the_open_load_follows_a_new_order_at_once()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var before = (await GetAsync(anonymous, Url)).GetProperty("openOrdersLoad").GetInt32();

        await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain, 7, 50m, "white")]));

        Assert.Equal(before + 7, (await GetAsync(anonymous, Url)).GetProperty("openOrdersLoad").GetInt32());
    }

    [Fact]
    public async Task S9_14_the_station_capacity_adds_the_active_stations_and_a_disabled_kind_takes_the_default()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var seeded = await GetAsync(anonymous, Url);
        foreach (var kind in new[] { "cutting", "assembly", "finishing", "packing" })
        {
            var sum = await factory.CountAsync($"SELECT COALESCE(sum(doors_per_day), 0) FROM operations.stations WHERE active AND kind = '{kind}'");
            Assert.Equal(sum, seeded.GetProperty("stations").GetProperty(kind).GetInt64());
        }

        var assembly = await OperationsApi.StationByKindAsync(owner, "assembly");
        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Stations}/{OperationsApi.IdOf(assembly)}", OperationsApi.Etag(assembly), new
        {
            name = assembly.GetProperty("name").GetString(),
            kind = "assembly",
            doorsPerDay = assembly.GetProperty("doorsPerDay").GetInt32(),
            active = false,
            sortOrder = assembly.GetProperty("sortOrder").GetInt32(),
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = await GetAsync(anonymous, Url);

        Assert.Equal(10, after.GetProperty("stations").GetProperty("assembly").GetInt32());
        Assert.Equal(seeded.GetProperty("stations").GetProperty("cutting").GetInt32(), after.GetProperty("stations").GetProperty("cutting").GetInt32());
    }

    [Fact]
    public async Task S9_14_a_second_station_of_a_kind_adds_to_the_capacity_and_the_minutes_are_the_bom_averages()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var seeded = await GetAsync(anonymous, Url);

        var created = await owner.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody("محطة قص ثانية", "cutting", 6));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var after = await GetAsync(anonymous, Url);

        Assert.Equal(seeded.GetProperty("stations").GetProperty("cutting").GetInt32() + 6, after.GetProperty("stations").GetProperty("cutting").GetInt32());
        foreach (var (kind, column) in new[] { ("cutting", "cutting_min"), ("assembly", "assembly_min"), ("finishing", "finishing_min"), ("packing", "packing_min") })
        {
            var average = await factory.ScalarAsync($"SELECT round(avg({column}) FILTER (WHERE {column} > 0)) FROM catalog.boms b JOIN catalog.products p ON p.id = b.product_id WHERE p.active");
            Assert.Equal(decimal.Parse(average, CultureInfo.InvariantCulture), after.GetProperty("minutesPerDoor").GetProperty(kind).GetDecimal());
        }
    }

    [Fact]
    public async Task S9_15_a_matching_if_none_match_is_a_304_and_a_change_gives_a_new_etag()
    {
        using var anonymous = factory.CreateBareClient();
        var first = await anonymous.GetAsync(Url);
        var etag = first.Headers.ETag!.Tag;
        using var again = new HttpRequestMessage(HttpMethod.Get, Url);
        again.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(etag));

        var second = await anonymous.SendAsync(again);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal(etag, second.Headers.ETag!.Tag);
        Assert.Empty(await second.Content.ReadAsByteArrayAsync());

        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var item = await StockApi.SeedItemAsync(factory, 7);
        Assert.Equal(HttpStatusCode.Created, (await StockApi.PostMoveAsync(owner, item, "in", 25m)).StatusCode);
        using var third = new HttpRequestMessage(HttpMethod.Get, Url);
        third.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(etag));
        var changed = await anonymous.SendAsync(third);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(etag, changed.Headers.ETag!.Tag);
    }

    [Fact]
    public async Task S9_16_posting_a_stock_move_changes_the_snapshot_at_once()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var item = await StockApi.SeedItemAsync(factory, 7);
        var key = await factory.ScalarAsync($"SELECT material_key FROM inventory.stock_items WHERE id = '{item}'");
        var before = (await GetAsync(anonymous, Url)).GetProperty("stock").GetProperty(key).GetDecimal();

        var move = await StockApi.PostMoveAsync(owner, item, "in", 40m);
        Assert.Equal(HttpStatusCode.Created, move.StatusCode);

        Assert.Equal(before + 40, (await GetAsync(anonymous, Url)).GetProperty("stock").GetProperty(key).GetDecimal());
    }

    [Fact]
    public async Task S9_18_sixty_concurrent_requests_after_the_cache_expires_run_the_queries_once()
    {
        using var anonymous = factory.CreateBareClient();
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["eta"]);
        var before = factory.Sql.Count;

        var responses = await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => anonymous.GetStringAsync(Url)));

        Assert.Single(responses.Distinct());
        Assert.Equal(7, factory.Sql.Count - before);
    }

    [Fact]
    public async Task The_snapshot_endpoint_answers_without_a_token_and_the_cached_second_request_does_not_touch_the_database()
    {
        using var anonymous = factory.CreateBareClient();
        await GetAsync(anonymous, Url);
        var before = factory.Sql.Count;

        await GetAsync(anonymous, Url);

        Assert.Equal(before, factory.Sql.Count);
    }
}
