using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>Spec 03 section 7: the ten products (always), the ten cost profiles and BOM headers (development; the BOM lines are part 07 seed), and the database constraints.</summary>
[Collection(ApiCollection.Name)]
public sealed class CatalogSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_ten_products_match_the_front_end_seed()
    {
        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM catalog.products WHERE active"));
        Assert.Equal(10, await factory.CountAsync("SELECT count(DISTINCT slug) FROM catalog.products"));
        Assert.Equal("باب WPC فاخر", await factory.ScalarAsync("SELECT name FROM catalog.products WHERE slug = 'wpc-luxury-door'"));
        Assert.Equal("168.000", await factory.ScalarAsync("SELECT price FROM catalog.products WHERE slug = 'wpc-luxury-door'"));
        Assert.Equal("WPVC", await factory.ScalarAsync("SELECT type FROM catalog.products WHERE slug = 'wpc-luxury-door'"));
        Assert.Equal("100x230", await factory.ScalarAsync("SELECT width || 'x' || height FROM catalog.products WHERE slug = 'wpc-luxury-door'"));
        Assert.Equal("باب داخلي اقتصادي مقاوم للرطوبة", await factory.ScalarAsync("SELECT description FROM catalog.products WHERE slug = 'pvc-plain-door'"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM catalog.products WHERE description IS NOT NULL"));
        Assert.Equal(
            "white,lightgrey,beige",
            await factory.ScalarAsync("SELECT string_agg(color, ',' ORDER BY sort_order) FROM catalog.product_colors c JOIN catalog.products p ON p.id = c.product_id WHERE p.slug = 'pvc-plain-door'"));
        Assert.Equal(33, await factory.CountAsync("SELECT count(*) FROM catalog.product_colors"));
        Assert.Equal("door-type", await factory.ScalarAsync("SELECT type_kind FROM catalog.products LIMIT 1"));
    }

    [Fact]
    public async Task The_ten_cost_profiles_are_42_percent_material_16_percent_labour_and_8_percent_overhead()
    {
        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM catalog.cost_profiles"));
        Assert.Equal("15.960", await factory.ScalarAsync("SELECT material_cost FROM catalog.cost_profiles c JOIN catalog.products p ON p.id = c.product_id WHERE p.slug = 'pvc-plain-door'"));
        Assert.Equal("6.080", await factory.ScalarAsync("SELECT labor_cost FROM catalog.cost_profiles c JOIN catalog.products p ON p.id = c.product_id WHERE p.slug = 'pvc-plain-door'"));
        Assert.Equal("8.00", await factory.ScalarAsync("SELECT DISTINCT overhead_pct FROM catalog.cost_profiles"));
        Assert.Equal("70.560", await factory.ScalarAsync("SELECT material_cost FROM catalog.cost_profiles c JOIN catalog.products p ON p.id = c.product_id WHERE p.slug = 'wpc-luxury-door'"));
    }

    [Fact]
    public async Task The_ten_bom_headers_have_the_front_end_minutes_and_the_81_seed_lines()
    {
        Assert.Equal(10, await factory.CountAsync("SELECT count(*) FROM catalog.boms"));
        Assert.Equal(96, await factory.CountAsync("SELECT count(*) FROM catalog.bom_lines"));
        Assert.Equal("18.00,30.00,10.00,6.00", await factory.ScalarAsync("SELECT cutting_min || ',' || assembly_min || ',' || finishing_min || ',' || packing_min FROM catalog.boms b JOIN catalog.products p ON p.id = b.product_id WHERE p.slug = 'pvc-plain-door'"));
        Assert.Equal("34.00,52.00,48.00,12.00", await factory.ScalarAsync("SELECT cutting_min || ',' || assembly_min || ',' || finishing_min || ',' || packing_min FROM catalog.boms b JOIN catalog.products p ON p.id = b.product_id WHERE p.slug = 'wpc-luxury-door'"));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing_while_the_tables_are_not_empty()
    {
        await factory.ExecuteAsync("DELETE FROM inventory.vouchers; DELETE FROM operations.jobs; DELETE FROM operations.inspections; DELETE FROM sales.orders");
        await factory.ExecuteAsync("DELETE FROM catalog.products WHERE slug = 'pvc-plain-door'");

        await factory.Services.SeedCatalogAsync();
        await factory.Services.SeedCatalogAsync();

        Assert.Equal(9, await factory.CountAsync("SELECT count(*) FROM catalog.products"));
        Assert.Equal(9, await factory.CountAsync("SELECT count(*) FROM catalog.cost_profiles"));
        Assert.Equal(9, await factory.CountAsync("SELECT count(*) FROM catalog.boms"));
    }

    [Fact]
    public async Task The_database_refuses_a_bad_size_a_bad_slug_a_wrong_kind_a_missing_lookup_and_a_duplicate_material()
    {
        const string insert = "INSERT INTO catalog.products (id, slug, type, type_kind, family, family_kind, name, name_en, width, height, price, active, created_at) VALUES (gen_random_uuid(), ";

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'a', 'PVC', 'door-type', 'plain', 'door-family', 'x', 'x', 40, 210, 5, true, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'a', 'PVC', 'door-type', 'plain', 'door-family', 'x', 'x', 90, 300, 5, true, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'a', 'PVC', 'door-type', 'plain', 'door-family', 'x', 'x', 90, 210, 0, true, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Bad Slug', 'PVC', 'door-type', 'plain', 'door-family', 'x', 'x', 90, 210, 5, true, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'a', 'plain', 'door-type', 'plain', 'door-family', 'x', 'x', 90, 210, 5, true, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'a', 'PVC', 'door-family', 'plain', 'door-family', 'x', 'x', 90, 210, 5, true, now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'pvc-plain-door', 'PVC', 'door-type', 'plain', 'door-family', 'x', 'x', 90, 210, 5, true, now())"));

        var productId = await factory.ScalarAsync("SELECT id FROM catalog.products WHERE slug = 'pvc-plain-door'");
        var item = await factory.ScalarAsync("SELECT id FROM inventory.stock_items WHERE material_key = 'profile_grey'"); // the seed BOM of this product does not use it
        var other = await factory.ScalarAsync("SELECT id FROM inventory.stock_items WHERE material_key = 'board_wpc'");
        await factory.ExecuteAsync($"INSERT INTO catalog.bom_lines (product_id, line_no, stock_item_id, qty_per_door, waste_pct) VALUES ('{productId}', 20, '{item}', 1, 0)");
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO catalog.bom_lines (product_id, line_no, stock_item_id, qty_per_door, waste_pct) VALUES ('{productId}', 21, '{item}', 1, 0)")); // the same material twice
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO catalog.bom_lines (product_id, line_no, stock_item_id, qty_per_door, waste_pct) VALUES ('{productId}', 22, '{other}', 0, 0)")); // a zero quantity
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO catalog.bom_lines (product_id, line_no, stock_item_id, qty_per_door, waste_pct) VALUES ('{productId}', 23, '{other}', 1, 120)")); // a waste above 100
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO catalog.bom_lines (product_id, line_no, stock_item_id, qty_per_door, waste_pct) VALUES ('{productId}', 24, '{Guid.NewGuid()}', 1, 0)")); // a material that is not a stock item (part 07 foreign key)
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM masterdata.lookups WHERE kind = 'door-family' AND code = 'luxury'"));
    }
}
