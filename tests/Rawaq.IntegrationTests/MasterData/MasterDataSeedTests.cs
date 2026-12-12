using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>Spec 02 section 7: the always-on seed (50 lookups, settings, 6 projects) matches the front end and is idempotent.</summary>
[Collection(ApiCollection.Name)]
public sealed class MasterDataSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("door-type", 2)]
    [InlineData("door-family", 8)]
    [InlineData("door-color", 6)]
    [InlineData("accessory", 5)]
    [InlineData("customer-type", 4)]
    [InlineData("stock-category", 6)]
    [InlineData("defect-category", 5)]
    [InlineData("check-item", 10)]
    [InlineData("sector", 4)]
    public async Task Each_kind_has_the_front_end_number_of_items(string kind, int count)
    {
        Assert.Equal(count, await factory.CountAsync($"SELECT count(*) FROM masterdata.lookups WHERE kind = '{kind}' AND active"));
        Assert.Equal(count, await factory.CountAsync($"SELECT count(DISTINCT sort_order) FROM masterdata.lookups WHERE kind = '{kind}'"));
    }

    [Fact]
    public async Task The_values_match_the_front_end_seed()
    {
        Assert.Equal("WPVC", await factory.ScalarAsync("SELECT material FROM masterdata.lookups WHERE kind = 'door-type' AND code = 'WPVC'"));
        Assert.Equal("WPC", await factory.ScalarAsync("SELECT name_ar FROM masterdata.lookups WHERE kind = 'door-type' AND code = 'WPVC'"));
        Assert.Equal("#6b4a32", await factory.ScalarAsync("SELECT hex FROM masterdata.lookups WHERE kind = 'door-color' AND code = 'walnut'"));
        Assert.Equal("22.000", await factory.ScalarAsync("SELECT price FROM masterdata.lookups WHERE kind = 'accessory' AND code = 'frame'"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'accessory' AND default_on"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'accessory' AND glass_only"));
        Assert.Equal("{PVC}", await factory.ScalarAsync("SELECT door_types::text FROM masterdata.lookups WHERE kind = 'check-item' AND code = 'pvc-seam'"));
        Assert.Equal("{}", await factory.ScalarAsync("SELECT door_types::text FROM masterdata.lookups WHERE kind = 'check-item' AND code = 'dim-size'"));
        Assert.Equal("dimension", await factory.ScalarAsync("SELECT category FROM masterdata.lookups WHERE kind = 'check-item' AND code = 'dim-size'"));
        Assert.Equal("defect-category", await factory.ScalarAsync("SELECT category_kind FROM masterdata.lookups WHERE kind = 'check-item' AND code = 'dim-size'"));
        Assert.Equal("{0,1,2,3,4}", await factory.ScalarAsync("SELECT working_days::text FROM masterdata.settings"));
        Assert.Equal("8.0", await factory.ScalarAsync("SELECT hours_per_day FROM masterdata.settings"));
        Assert.Equal(5, await factory.CountAsync("SELECT jsonb_array_length(presets) FROM masterdata.settings"));
        Assert.Equal(6, await factory.CountAsync("SELECT count(*) FROM masterdata.site_projects WHERE active"));
        Assert.Equal("sector", await factory.ScalarAsync("SELECT sector_kind FROM masterdata.site_projects LIMIT 1"));
    }

    [Fact]
    public async Task Seeding_again_adds_what_is_missing_and_never_overwrites_the_owner_edits()
    {
        await factory.ExecuteAsync("UPDATE masterdata.lookups SET name_ar = 'اسم معدّل' WHERE kind = 'sector' AND code = 'villas'");
        await factory.ExecuteAsync("TRUNCATE crm.customers CASCADE"); // the seeded customers use the customer types, so the database would refuse the delete
        await factory.ExecuteAsync("DELETE FROM masterdata.lookups WHERE kind = 'customer-type' AND code = 'individual'");
        await factory.ExecuteAsync("UPDATE masterdata.settings SET hours_per_day = 6");
        await factory.ExecuteAsync("DELETE FROM masterdata.site_projects WHERE doors > 100");

        await factory.Services.SeedMasterDataAsync();
        await factory.Services.SeedMasterDataAsync();

        Assert.Equal("اسم معدّل", await factory.ScalarAsync("SELECT name_ar FROM masterdata.lookups WHERE kind = 'sector' AND code = 'villas'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'customer-type' AND code = 'individual'"));
        Assert.Equal(57, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups")); // the 50 of part 02 and the 7 lost reasons of part 22
        Assert.Equal("6.0", await factory.ScalarAsync("SELECT hours_per_day FROM masterdata.settings"));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM masterdata.site_projects"));
    }

    [Fact]
    public async Task The_database_itself_refuses_a_code_that_points_at_the_wrong_list_or_a_missing_lookup()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(
            "INSERT INTO masterdata.site_projects (id, sector, sector_kind, name_ar, name_en, city_ar, city_en, doors, year, family, family_kind, color, color_kind, active, sort_order, created_at) "
            + "VALUES (gen_random_uuid(), 'plain', 'sector', 'a', 'a', 'a', 'a', 1, 2026, 'plain', 'door-family', 'white', 'door-color', true, 1, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(
            "INSERT INTO masterdata.site_projects (id, sector, sector_kind, name_ar, name_en, city_ar, city_en, doors, year, family, family_kind, color, color_kind, active, sort_order, created_at) "
            + "VALUES (gen_random_uuid(), 'villas', 'door-color', 'a', 'a', 'a', 'a', 1, 2026, 'plain', 'door-family', 'white', 'door-color', true, 1, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM masterdata.lookups WHERE kind = 'defect-category' AND code = 'surface'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("INSERT INTO masterdata.settings (id, min_w) VALUES (gen_random_uuid(), 1)"));
    }
}
