using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.15 (the daily maintenance reminder: one message per order, the doors move on, a second run adds nothing) and S19.20 (the team numbers part 24 reads).</summary>
[Collection(ApiCollection.Name)]
public sealed class MaintenanceReminderTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    private Task<Rawaq.Domain.Common.Result<Rawaq.Application.Abstractions.Notifications.DailyTaskRunResult>> RunAsync() =>
        factory.Services.GetRequiredService<DailyTaskRunner>().RunNowAsync("aftersales-maintenance", CancellationToken.None);

    [Fact]
    public async Task S19_15_an_order_with_three_doors_due_gets_one_message_and_the_doors_move_12_months_on_and_a_second_run_adds_nothing()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, no) = await AftersalesApi.InstalledManuallyAsync(owner, products, 3);
        await factory.ExecuteAsync($"UPDATE aftersales.door_units SET next_maintenance_on = '{OrdersApi.Today()}' WHERE order_id = '{id}'");

        var first = await RunAsync();

        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Code : string.Empty);
        Assert.Equal("done", first.Value.Status);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'aftersales-maintenance-reminder'"));
        var message = await factory.ScalarAsync("SELECT body FROM messaging.outbound_messages WHERE template_code = 'aftersales-maintenance-reminder'");
        Assert.Contains("(3)", message, StringComparison.Ordinal);
        Assert.Contains("/d/", message, StringComparison.Ordinal);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE subject_type = 'orders' AND subject_id = '{id}' AND dedupe_key = 'maint:{id}:{OrdersApi.Today()}'"));
        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND next_maintenance_on = '{OrdersApi.Today()}'::date + interval '12 months' AND maintenance_cycles = 1"));
        Assert.Contains(no, await factory.ScalarAsync($"SELECT min(code) FROM aftersales.door_units WHERE order_id = '{id}'"), StringComparison.Ordinal);

        var second = await RunAsync();

        Assert.True(second.IsSuccess);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'aftersales-maintenance-reminder'"));
        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND maintenance_cycles = 1"));
    }

    [Fact]
    public async Task A_cancelled_order_an_inactive_door_a_future_date_and_an_interval_of_zero_get_no_reminder_and_a_customer_without_a_phone_is_skipped()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (cancelled, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var (inactive, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var (future, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var (noPhone, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        await factory.ExecuteAsync($"UPDATE aftersales.door_units SET next_maintenance_on = '{OrdersApi.Today()}' WHERE order_id IN ('{cancelled}', '{inactive}', '{noPhone}')");
        await factory.ExecuteAsync($"UPDATE aftersales.door_units SET active = false, inactive_reason = 'removed', inactive_since = now() WHERE order_id = '{inactive}'");
        await factory.ExecuteAsync($"UPDATE aftersales.door_units SET next_maintenance_on = '{OrdersApi.DaysFromToday(3)}' WHERE order_id = '{future}'");
        var order = await OrdersApi.GetAsync(owner, cancelled);
        Assert.True((await OrdersApi.CancelAsync(owner, cancelled, OrdersApi.Etag(order))).IsSuccessStatusCode);
        var customer = await factory.ScalarAsync($"SELECT customer_id FROM sales.orders WHERE id = '{noPhone}'");
        var phone = await factory.ScalarAsync($"SELECT phone FROM crm.customers WHERE id = '{customer}'");
        await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '1234567' WHERE id = '{customer}'");
        try
        {

        var run = await RunAsync();

        Assert.True(run.IsSuccess);
        Assert.Contains("تخطّي 1", run.Value.Summary, StringComparison.Ordinal);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'aftersales-maintenance-reminder'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{noPhone}' AND maintenance_cycles = 0"));

        await factory.ExecuteAsync("UPDATE masterdata.settings SET maintenance_interval_months = 0");
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["settings", "master-data"]);
        var off = await RunAsync();
        Assert.Contains("متوقف", off.Value.Summary, StringComparison.Ordinal);
        }
        finally
        {
            await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '{phone}' WHERE id = '{customer}'");
        }
    }

    [Fact]
    public async Task S19_20_the_stats_of_a_team_count_the_units_it_installed_and_the_tickets_on_them_without_the_cancelled_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 5);
        var units = (await AftersalesApi.UnitsOfAsync(owner, id)).GetProperty("items").EnumerateArray().Select(AftersalesApi.IdOf).ToArray();
        await AftersalesApi.CreateTicketOkAsync(owner, id, units[0]);
        var paid = await AftersalesApi.CreateTicketOkAsync(owner, id, units[1]);
        Assert.True((await AftersalesApi.UpdateTicketAsync(owner, paid, inWarranty: false, charge: 10m)).IsSuccessStatusCode);
        var cancelled = await AftersalesApi.CreateTicketOkAsync(owner, id, units[2]);
        Assert.True((await AftersalesApi.StatusAsync(owner, cancelled, "cancelled")).IsSuccessStatusCode);
        await AftersalesApi.CreateTicketOkAsync(owner, id); // on the whole order: no door, so no team

        using var scope = factory.Services.CreateScope();
        var today = DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var stats = await scope.ServiceProvider.GetRequiredService<IServiceTicketStats>().ForTeamsAsync(today, today, CancellationToken.None);

        var mine = Assert.Single(stats, s => s.TeamId == team);
        Assert.Equal(5, mine.InstalledUnits);
        Assert.Equal(2, mine.Tickets);
        Assert.Equal(1, mine.InWarrantyTickets);
        var tomorrow = today.AddDays(1);
        var none = await scope.ServiceProvider.GetRequiredService<IServiceTicketStats>().ForTeamsAsync(tomorrow, tomorrow.AddDays(3), CancellationToken.None);
        Assert.DoesNotContain(none, s => s.TeamId == team);
    }
}
