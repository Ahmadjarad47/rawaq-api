using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.Messaging;

namespace Rawaq.IntegrationTests.MarginWatch;

/// <summary>S23.11 and S23.12 (R11 to R13): the staff notification after a cost change and the daily scan.</summary>
[Collection(ApiCollection.Name)]
public sealed class MarginAlertTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => MarginApi.ResetAsync(factory);

    public Task DisposeAsync() => MarginApi.CleanUpAsync(factory);

    private async Task<HttpClient> OwnerAsync() => await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    /// <summary>Two open quotes of a door that costs 70 and sells at 100 (a 30% margin), and the material that makes most of the cost.</summary>
    private async Task<(Guid Item, string FirstQuote, string SecondQuote)> HealthyQuotesAsync(HttpClient owner)
    {
        var a = await MarginApi.ItemAsync(owner, "مادة الإنذار", 2.000m);
        var b = await MarginApi.ItemAsync(owner, "مادة أخرى", 1.000m);
        var product = await MarginApi.ProductAsync(owner, "Alert Door", 100m);
        await MarginApi.SetBomAsync(owner, product, (a, 30m, 0m, null, false), (b, 10m, 0m, null, false));
        return (a, await MarginApi.QuoteAsync(factory, product), await MarginApi.QuoteAsync(factory, product));
    }

    [Fact]
    public async Task S23_11_a_price_rise_that_pushes_lines_under_the_limit_makes_one_notification_for_the_holders_of_accounting_view_and_a_second_rise_adds_none()
    {
        using var owner = await OwnerAsync();
        var (item, _, _) = await HealthyQuotesAsync(owner);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-dropped'"));

        await MarginApi.ChangeCostAsync(owner, item, "مادة الإنذار", 2.500m);

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-dropped'"));
        Assert.Equal("accounting.view", await factory.ScalarAsync("SELECT audience_permission FROM messaging.notifications WHERE kind = 'margin-dropped'"));
        Assert.Equal("/admin/accounting/margin-watch", await factory.ScalarAsync("SELECT link FROM messaging.notifications WHERE kind = 'margin-dropped'"));
        Assert.Contains("2 بند", await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE kind = 'margin-dropped'"), StringComparison.Ordinal);
        Assert.Contains("25%", await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE kind = 'margin-dropped'"), StringComparison.Ordinal);
        Assert.Equal(1, (await MessagingApi.ListAsync(owner)).GetProperty("total").GetInt32());

        var holder = Guid.CreateVersion7();
        var other = Guid.CreateVersion7();
        factory.Permissions.Grant(holder, "accounting.view");
        factory.Permissions.Grant(other, "quotes.view");
        using var holderClient = factory.ClientFor(holder);
        using var otherClient = factory.ClientFor(other);
        Assert.Equal(1, (await MessagingApi.ListAsync(holderClient)).GetProperty("total").GetInt32());
        Assert.Equal(0, (await MessagingApi.ListAsync(otherClient)).GetProperty("total").GetInt32());

        // The same lines are still under the limit: another rise of the same material tells nothing new.
        await MarginApi.ChangeCostAsync(owner, item, "مادة الإنذار", 2.600m);

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-dropped'"));
    }

    [Fact]
    public async Task A_price_fall_or_a_rise_that_keeps_the_lines_above_the_limit_tells_nothing()
    {
        using var owner = await OwnerAsync();
        var (item, _, _) = await HealthyQuotesAsync(owner);

        await MarginApi.ChangeCostAsync(owner, item, "مادة الإنذار", 2.100m);
        await MarginApi.ChangeCostAsync(owner, item, "مادة الإنذار", 1.500m);

        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.notifications"));
    }

    [Fact]
    public async Task A_purchase_receipt_that_raises_the_price_tells_the_staff_through_the_same_notification()
    {
        using var owner = await OwnerAsync();
        var (item, _, _) = await HealthyQuotesAsync(owner);
        var po = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((item, 10m, 2.500m))));
        var id = po.GetProperty("id").GetGuid();
        var sent = await StockApi.PoActionAsync(owner, id, "send", StockApi.Etag(po));

        var received = await StockApi.PoActionAsync(owner, id, "receive", StockApi.EtagOf(sent));

        Assert.Equal(System.Net.HttpStatusCode.OK, received.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-dropped'"));
        Assert.Equal(item.ToString(), await factory.ScalarAsync("SELECT subject_id::text FROM messaging.notifications WHERE kind = 'margin-dropped'"));
    }

    [Fact]
    public async Task S23_12_running_the_daily_task_twice_on_the_same_day_makes_one_summary_notification()
    {
        using var owner = await OwnerAsync();
        var product = await MarginApi.ProductAsync(owner, "Daily Door", 60m);
        var item = await MarginApi.ItemAsync(owner, "مادة يومية", 2.000m);
        await MarginApi.SetBomAsync(owner, product, (item, 25m, 0m, null, false));
        await MarginApi.QuoteAsync(factory, product);
        await MarginApi.OrderAsync(owner, product, 60m);
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

        var first = await MarginApi.RunDailyAsync(factory.Services, day);
        var second = await MarginApi.RunDailyAsync(factory.Services, day);

        Assert.Contains("2", first, StringComparison.Ordinal);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-daily'"));
        Assert.Contains("2 بند", await factory.ScalarAsync("SELECT title_ar FROM messaging.notifications WHERE kind = 'margin-daily'"), StringComparison.Ordinal);
        Assert.Equal($"margin-daily:{day:yyyy-MM-dd}", await factory.ScalarAsync("SELECT dedupe_key FROM messaging.notifications WHERE kind = 'margin-daily'"));
        Assert.DoesNotContain("2 بند جديد", second, StringComparison.Ordinal);
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM inventory.margin_alert_marks"));
    }

    [Fact]
    public async Task R13_a_line_that_recovers_and_drops_again_is_told_again_and_one_that_stays_under_is_not()
    {
        using var owner = await OwnerAsync();
        var product = await MarginApi.ProductAsync(owner, "Recover Door", 60m);
        var item = await MarginApi.ItemAsync(owner, "مادة التعافي", 2.000m);
        await MarginApi.SetBomAsync(owner, product, (item, 25m, 0m, null, false));
        var no = await MarginApi.OrderAsync(owner, product, 60m);
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

        await MarginApi.RunDailyAsync(factory.Services, day);
        await MarginApi.RunDailyAsync(factory.Services, day.AddDays(1));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-daily'"));

        // The price goes up: the line is above the limit, the scan forgets it; a later drop is told again.
        await factory.ExecuteAsync($"UPDATE sales.order_items SET unit_price = 100 WHERE order_id = (SELECT id FROM sales.orders WHERE order_no = '{no}')");
        await MarginApi.EvictAsync(factory);
        await MarginApi.RunDailyAsync(factory.Services, day.AddDays(2));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM inventory.margin_alert_marks"));
        await factory.ExecuteAsync($"UPDATE sales.order_items SET unit_price = 60 WHERE order_id = (SELECT id FROM sales.orders WHERE order_no = '{no}')");
        await MarginApi.EvictAsync(factory);
        await MarginApi.RunDailyAsync(factory.Services, day.AddDays(3));

        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'margin-daily'"));
    }

    [Fact]
    public async Task The_daily_task_is_registered_with_the_runner_under_its_own_code()
    {
        var tasks = factory.Services.GetService(typeof(Rawaq.Application.Abstractions.Notifications.IDailyTaskRunner)) as Rawaq.Application.Abstractions.Notifications.IDailyTaskRunner;

        Assert.Contains(tasks!.Tasks, t => t.Code == "margin-watch");
        await Task.CompletedTask;
    }
}
