using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>S18.12 to S18.17: the daily task runner (once a day, retries, the hour) and the morning digest.</summary>
[Collection(ApiCollection.Name)]
public sealed class DailyTaskTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync().ContinueWith(_ => factory.ResetMessagingAsync(), TaskScheduler.Default).Unwrap();

    public async Task DisposeAsync()
    {
        MessagingHosts.ResetChannelFlags();
        await factory.ResetOrdersAsync();
        await factory.ResetMessagingAsync();
    }

    private async Task<HttpClient> OwnerAsync() => await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    /// <summary>How many daily tasks the host has registered (each part adds its own, so the count is read, not fixed).</summary>
    private static int TaskCount(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        return scope.ServiceProvider.GetServices<IDailyTask>().Count();
    }

    [Fact]
    public async Task S18_12_two_instances_at_the_same_moment_run_a_task_once_and_leave_one_row()
    {
        var clock = MessagingHosts.ClockAt(10);
        using var first = MessagingHosts.Host(factory, clock);
        using var second = MessagingHosts.Host(factory, clock);

        var ran = await Task.WhenAll(
            first.Services.GetRequiredService<DailyTaskRunner>().TickAsync(CancellationToken.None),
            second.Services.GetRequiredService<DailyTaskRunner>().TickAsync(CancellationToken.None));

        Assert.Equal(TaskCount(first.Services), ran.Sum());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.daily_job_runs WHERE task_code = 'digest'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.daily_job_runs WHERE task_code = 'notifications-cleanup'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'digest'"));
        Assert.Equal("done", await factory.ScalarAsync("SELECT status FROM messaging.daily_job_runs WHERE task_code = 'digest'"));
    }

    [Fact]
    public async Task S18_13_a_failing_task_is_recorded_and_retried_after_thirty_minutes()
    {
        var clock = MessagingHosts.ClockAt(10);
        using var host = MessagingHosts.Host(factory, clock, extraTask: new FlakyTask(1));
        var runner = host.Services.GetRequiredService<DailyTaskRunner>();

        await runner.TickAsync(CancellationToken.None);
        Assert.Equal("failed", await factory.ScalarAsync("SELECT status FROM messaging.daily_job_runs WHERE task_code = 'flaky-test'"));
        Assert.Equal("1", await factory.ScalarAsync("SELECT attempt FROM messaging.daily_job_runs WHERE task_code = 'flaky-test'"));
        Assert.Contains("boom", await factory.ScalarAsync("SELECT error FROM messaging.daily_job_runs WHERE task_code = 'flaky-test'"), StringComparison.Ordinal);

        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(0, await runner.TickAsync(CancellationToken.None));

        clock.Advance(TimeSpan.FromMinutes(21));
        Assert.Equal(1, await runner.TickAsync(CancellationToken.None));
        Assert.Equal("done", await factory.ScalarAsync("SELECT status FROM messaging.daily_job_runs WHERE task_code = 'flaky-test'"));
        Assert.Equal("2", await factory.ScalarAsync("SELECT attempt FROM messaging.daily_job_runs WHERE task_code = 'flaky-test'"));
    }

    [Fact]
    public async Task S18_14_nothing_runs_before_the_hour_it_runs_after_and_again_the_next_day()
    {
        var clock = MessagingHosts.ClockAt(5);
        using var host = MessagingHosts.Host(factory, clock);
        var runner = host.Services.GetRequiredService<DailyTaskRunner>();

        Assert.Equal(0, await runner.TickAsync(CancellationToken.None));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.daily_job_runs"));

        clock.Advance(TimeSpan.FromHours(3));
        Assert.Equal(TaskCount(host.Services), await runner.TickAsync(CancellationToken.None));
        Assert.Equal(0, await runner.TickAsync(CancellationToken.None));

        // R16: a server that was down at the hour runs the tasks when it is up, still the same day; the days missed are not made up.
        clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(TaskCount(host.Services), await runner.TickAsync(CancellationToken.None));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM messaging.daily_job_runs WHERE task_code = 'digest'"));
    }

    [Fact]
    public async Task S18_15_running_the_digest_by_hand_twice_leaves_one_notification()
    {
        var owner = await OwnerAsync();

        var first = await owner.PostAsync("/api/v1/daily-tasks/digest/run", null);
        var second = await owner.PostAsync("/api/v1/daily-tasks/digest/run", null);
        var unknown = await owner.PostAsync("/api/v1/daily-tasks/nope/run", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("done", (await MessagingApi.JsonAsync(first)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("done", (await MessagingApi.JsonAsync(second)).GetProperty("status").GetString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'digest'"));
        Assert.Equal("2", await factory.ScalarAsync("SELECT attempt FROM messaging.daily_job_runs WHERE task_code = 'digest'"));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("DailyTask.NotFound", await IdentityApi.CodeAsync(unknown));

        var listResponse = await owner.GetAsync("/api/v1/daily-tasks");
        Assert.True(listResponse.IsSuccessStatusCode, await listResponse.Content.ReadAsStringAsync());
        var list = await IdentityApi.JsonAsync(listResponse);
        Assert.Equal(7, list.GetProperty("hour").GetInt32());
        var digest = list.GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("code").GetString() == "digest");
        Assert.Equal("done", digest.GetProperty("lastRuns")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task S18_16_the_digest_has_the_blocks_with_the_right_numbers_in_order_and_a_quiet_day_says_so()
    {
        var owner = await OwnerAsync();
        var today = IdentityApi.KuwaitToday();
        var yesterday = OrdersApi.DaysFromToday(-1);
        await factory.ExecuteAsync(
            $"""
            UPDATE sales.orders SET due_date = '{OrdersApi.DaysFromToday(-3)}' WHERE id IN (SELECT id FROM sales.orders WHERE status IN ('pending','in-progress') ORDER BY order_no LIMIT 2);
            UPDATE inventory.stock_items SET qty = 0 WHERE id = (SELECT id FROM inventory.stock_items WHERE active ORDER BY name LIMIT 1);
            UPDATE operations.jobs SET job_date = '{today}' WHERE id = (SELECT id FROM operations.jobs WHERE status <> 'failed' ORDER BY id LIMIT 1);
            """);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products, 500m);
        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 120.5m, yesterday);
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        await factory.DrainOutboxAsync();

        var overdue = await factory.CountAsync($"SELECT count(*) FROM sales.orders WHERE status IN ('pending','in-progress') AND due_date < '{today}'");
        var collected = await factory.ScalarAsync($"SELECT to_char(COALESCE(sum(p.amount), 0), 'FM999999990.000') FROM sales.order_payments p JOIN sales.orders o ON o.id = p.order_id WHERE o.status <> 'cancelled' AND p.paid_on = '{yesterday}'");
        var low = await factory.CountAsync("SELECT count(*) FROM inventory.stock_items WHERE active AND qty <= min_qty");
        var jobs = await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE job_date = '{today}' AND status <> 'failed'");
        Assert.True(overdue >= 2 && low >= 1 && jobs >= 1);

        var digest = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/digest"));
        var blocks = digest.GetProperty("blocks").EnumerateArray().ToList();

        Assert.Equal("bad", digest.GetProperty("severity").GetString());
        Assert.Equal(["overdue", "collected", "low-stock", "jobs"], blocks.Take(4).Select(b => b.GetProperty("code").GetString()));
        Assert.Equal(blocks.Select(b => b.GetProperty("order").GetInt32()).Order(), blocks.Select(b => b.GetProperty("order").GetInt32()));
        Assert.Equal($"{overdue} overdue orders", blocks[0].GetProperty("lines")[0].GetProperty("en").GetString());
        Assert.StartsWith($"KWD {collected} from", blocks[1].GetProperty("lines")[0].GetProperty("en").GetString(), StringComparison.Ordinal);
        Assert.StartsWith($"{low} items", blocks[2].GetProperty("lines")[0].GetProperty("en").GetString(), StringComparison.Ordinal);
        Assert.Equal("/admin/orders", blocks[0].GetProperty("link").GetString());

        await factory.ExecuteAsync("TRUNCATE sales.orders, inventory.stock_items, operations.jobs, sales.quotes CASCADE");
        var quiet = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/insights/digest"));
        Assert.Empty(quiet.GetProperty("blocks").EnumerateArray());
        Assert.Equal("info", quiet.GetProperty("severity").GetString());
        await owner.PostAsync("/api/v1/daily-tasks/digest/run", null);
        Assert.Equal("يوم هادي، ما في شي مستعجل", await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE kind = 'digest'"));
    }

    [Fact]
    public async Task S18_17_the_digest_email_is_skipped_when_smtp_is_off_and_sent_to_each_dashboard_user_when_it_is_on()
    {
        var owner = await OwnerAsync();
        await factory.ExecuteAsync("UPDATE masterdata.settings SET digest_email = true");

        var off = await owner.PostAsync("/api/v1/daily-tasks/digest/run", null);
        Assert.Equal("done", (await MessagingApi.JsonAsync(off)).GetProperty("status").GetString());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages"));

        var clock = MessagingHosts.ClockAt(10);
        var email = new FakeChannel(Rawaq.Domain.Messaging.MessageChannel.Email);
        using var host = MessagingHosts.Host(factory, clock, email: email);
        var result = await host.Services.GetRequiredService<DailyTaskRunner>().RunNowAsync("digest", CancellationToken.None);

        Assert.True(result.IsSuccess);
        var queued = await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE channel = 'email' AND status = 'queued'");
        Assert.True(queued >= 1);
        Assert.Equal(queued, await factory.CountAsync("SELECT count(DISTINCT to_email) FROM messaging.outbound_messages"));
        Assert.Equal(queued, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE email_subject LIKE 'ملخص اليوم — %'"));

        var tried = await host.Services.GetRequiredService<OutboundMessageSender>().TickAsync(CancellationToken.None);
        Assert.Equal(queued, tried);
        Assert.Equal(queued, email.Sent.Count);
        Assert.Equal(queued, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE status = 'sent' AND attempts = 1"));
    }

    [Fact]
    public async Task The_settings_carry_the_messaging_section_and_validate_it_S18_20()
    {
        var owner = await OwnerAsync();
        var settings = await owner.GetAsync("/api/v1/settings");
        var messaging = (await IdentityApi.JsonAsync(settings)).GetProperty("messaging");
        Assert.Equal(7, messaging.GetProperty("dailyTasksHour").GetInt32());
        Assert.True(messaging.GetProperty("digestEnabled").GetBoolean());
        Assert.False(messaging.GetProperty("whatsappEnabled").GetBoolean());
        Assert.False(messaging.GetProperty("emailEnabled").GetBoolean());
        var etag = settings.Headers.ETag?.ToString() ?? await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/messaging", etag, new { dailyTasksHour = 24, digestEnabled = true, digestEmail = false, customerMessageLang = "fr" });
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Settings.MessagingInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["dailyTasksHour", "customerMessageLang"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));

        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/messaging", null, new { dailyTasksHour = 8, digestEnabled = true, digestEmail = false, customerMessageLang = "en" });
        Assert.Equal((HttpStatusCode)428, missing.StatusCode);

        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/messaging", etag, new { dailyTasksHour = 8, digestEnabled = false, digestEmail = true, customerMessageLang = "en" });
        var body = await IdentityApi.JsonAsync(ok);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(8, body.GetProperty("messaging").GetProperty("dailyTasksHour").GetInt32());
        Assert.Equal("en", body.GetProperty("messaging").GetProperty("customerMessageLang").GetString());

        // The new language is what a message without lang uses.
        var message = await MessagingApi.PostMessageAsync(owner, new { templateCode = "general", to = new { name = "Ali", phone = "99123456" }, vars = new { text = "ready" } });
        Assert.StartsWith("Hello Ali, ready", (await MessagingApi.JsonAsync(message)).GetProperty("body").GetString(), StringComparison.Ordinal);
    }
}
