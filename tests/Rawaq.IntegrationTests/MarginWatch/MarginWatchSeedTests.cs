using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MarginWatch;

/// <summary>Spec 23 section 6: the development seed (three price changes, two open quotes and an order in the measure stage) makes the watch non-empty; always: the default settings.</summary>
[Collection(ApiCollection.Name)]
public sealed class MarginWatchSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => MarginApi.ResetAsync(factory);

    public Task DisposeAsync() => MarginApi.CleanUpAsync(factory);

    [Fact]
    public async Task The_development_seed_makes_three_price_changes_and_three_lines_under_the_limit_once()
    {
        await factory.ResetOrdersAsync();
        await factory.ExecuteAsync("TRUNCATE inventory.cost_changes");
        var quotesBefore = await factory.CountAsync("SELECT count(*) FROM sales.quotes");
        var ordersBefore = await factory.CountAsync("SELECT count(*) FROM sales.orders");

        await factory.Services.SeedMarginWatchAsync();
        await factory.Services.SeedMarginWatchAsync();
        await MarginApi.EvictAsync(factory);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes WHERE source = 'manual'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM inventory.cost_changes WHERE source = 'po-receive'"));
        Assert.Equal(quotesBefore + 2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        Assert.Equal(ordersBefore + 1, await factory.CountAsync("SELECT count(*) FROM sales.orders"));
        var list = await MarginApi.ListAsync(owner, "pageSize=200");
        var rows = list.GetProperty("items").EnumerateArray().ToList();
        Assert.True(rows.Count >= 3, "the seeded lines are listed");
        Assert.Contains(rows, r => r.GetProperty("reason").GetString() == "materials" && r.GetProperty("drivers").GetArrayLength() > 0);
    }

    [Fact]
    public async Task The_margin_settings_start_at_25_percent_30_days_and_cost_from_receipt()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var settings = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/settings"));
        var margin = settings.GetProperty("margin");

        Assert.Equal(25m, margin.GetProperty("minMarginPercent").GetDecimal());
        Assert.Equal(30, margin.GetProperty("lookbackDays").GetInt32());
        Assert.True(margin.GetProperty("costFromReceipt").GetBoolean());
        Assert.NotNull(factory.Services.GetService<MarginWatchSeeder>() ?? factory.Services.CreateScope().ServiceProvider.GetService<MarginWatchSeeder>());
    }
}
