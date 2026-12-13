using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>Spec 19 section 7: the development data (door units for the seed orders at the Installed stage, six tickets in different states, one expired warranty, one maintenance due today), seeded once.</summary>
[Collection(ApiCollection.Name)]
public sealed class AftersalesSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    [Fact]
    public async Task The_seed_makes_units_for_the_installed_seed_orders_and_six_tickets_and_running_it_again_changes_nothing()
    {
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM aftersales.door_units"));

        await factory.Services.SeedAftersalesAsync();
        var units = await factory.CountAsync("SELECT count(*) FROM aftersales.door_units");
        await factory.Services.SeedAftersalesAsync();

        Assert.True(units > 6);
        Assert.Equal(units, await factory.CountAsync("SELECT count(*) FROM aftersales.door_units"));
        Assert.Equal(units, await factory.CountAsync("SELECT sum(door_count) FROM sales.orders WHERE stage = 5"));
        Assert.Equal(6, await factory.CountAsync("SELECT count(*) FROM aftersales.service_tickets"));
        Assert.Equal(5, await factory.CountAsync("SELECT count(DISTINCT status) FROM aftersales.service_tickets"));
        Assert.True(await factory.CountAsync("SELECT count(*) FROM aftersales.door_units WHERE warranty_ends_on < current_date") >= 1);
        Assert.True(await factory.CountAsync("SELECT count(*) FROM aftersales.door_units WHERE next_maintenance_on = (now() AT TIME ZONE 'Asia/Kuwait')::date") >= 1);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM aftersales.service_tickets WHERE charge_amount = 15 AND NOT in_warranty"));
        Assert.Equal(6, await factory.CountAsync($"SELECT value FROM numbering.counters WHERE scope = 'service' AND year = {AftersalesApi.Year()}"));
    }
}
