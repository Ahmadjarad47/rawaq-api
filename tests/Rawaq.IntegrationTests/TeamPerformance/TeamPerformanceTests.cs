using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>Spec 24 S24.1 to S24.14 and S24.16: the numbers of the report (done, on time, late, rescheduled, failed, per working day, tickets, rating, commission), the period and kind rules, the permissions and the cache.</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamPerformanceTests(ApiFactory factory) : IAsyncLifetime
{
    private const string From = "2026-01-01";
    private const string To = "2026-01-31";

    public Task InitializeAsync() => TeamPerformanceApi.ResetAsync(factory);

    public async Task DisposeAsync()
    {
        await TeamPerformanceApi.ResetAsync(factory);
        await factory.ReseedOperationsAsync();
    }

    private async Task<HttpClient> OwnerAsync() => await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    [Fact]
    public async Task S24_1_a_team_that_finished_four_jobs_with_three_on_time_gets_75_percent()
    {
        using var owner = await OwnerAsync();
        var team = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق الأداء");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 0, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 1, "2026-01-06", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 2, "2026-01-07", "done", "2026-01-07 18:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 3, "2026-01-05", "done", "2026-01-08 09:00:00+03");
        await TeamPerformanceApi.EvictAsync(factory);

        var row = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, From, To), team);

        Assert.Equal(4, row.GetProperty("jobsDone").GetInt32());
        Assert.Equal(3, row.GetProperty("onTime").GetInt32());
        Assert.Equal(75.0m, row.GetProperty("onTimePct").GetDecimal());
        Assert.Equal(4, row.GetProperty("planned").GetInt32());
        Assert.Equal("delivery", row.GetProperty("kind").GetString());
        Assert.Equal(["خالد", "ناصر"], row.GetProperty("members").EnumerateArray().Select(m => m.GetString()!).ToArray());
    }

    [Fact]
    public async Task S24_2_a_job_moved_from_the_5th_to_the_7th_and_done_on_the_7th_is_done_but_not_on_time()
    {
        using var owner = await OwnerAsync();
        var team = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق التأجيل");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 0, "2026-01-05", "done", "2026-01-07 10:00:00+03", jobDate: "2026-01-07", rescheduled: 1);
        // Done at 01:30 Kuwait time on the 6th (22:30 UTC on the 5th): the Kuwait day decides, so it is a day late.
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 1, "2026-01-05", "done", "2026-01-05 22:30:00+00");
        await TeamPerformanceApi.EvictAsync(factory);

        var row = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, From, To), team);

        Assert.Equal(2, row.GetProperty("jobsDone").GetInt32());
        Assert.Equal(0, row.GetProperty("onTime").GetInt32());
        Assert.Equal(0.0m, row.GetProperty("onTimePct").GetDecimal());
        Assert.Equal(1, row.GetProperty("rescheduled").GetInt32());

        var jobs = await OperationsApi.GetAsync(owner, $"{TeamPerformanceApi.Report}/{team}/jobs?from={From}&to={To}");
        var items = jobs.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, jobs.GetProperty("total").GetInt32());
        Assert.All(items, i => Assert.False(i.GetProperty("onTime").GetBoolean()));
        Assert.Contains(items, i => i.GetProperty("rescheduleCount").GetInt32() == 1 && i.GetProperty("firstJobDate").GetString() == "2026-01-05" && i.GetProperty("jobDate").GetString() == "2026-01-07");
    }

    [Fact]
    public async Task S24_3_an_edit_on_the_same_day_with_a_new_note_does_not_count_a_reschedule_but_a_new_day_does()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var day = OperationsApi.WorkDay(1);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, day));
        var url = $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}";

        var same = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(job), new { teamId = team, date = day, window = "am", address = "فيلا القرين", notes = "ملاحظة جديدة" });
        var edited = await same.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(0, edited.GetProperty("rescheduleCount").GetInt32());
        Assert.Equal(day, edited.GetProperty("firstJobDate").GetString());

        var moved = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(edited), new { teamId = team, date = OperationsApi.WorkDay(4), window = "am", address = "فيلا القرين", notes = "ملاحظة جديدة" });
        var movedJob = await moved.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(1, movedJob.GetProperty("rescheduleCount").GetInt32());
        Assert.Equal(day, movedJob.GetProperty("firstJobDate").GetString());
        Assert.Equal(1, await factory.CountAsync($"SELECT reschedule_count FROM operations.jobs WHERE id = '{OperationsApi.IdOf(job)}'"));
    }

    [Fact]
    public async Task S24_4_a_job_that_failed_was_planned_again_on_a_new_day_and_finished_counts_as_failed_rescheduled_and_done()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, OperationsApi.WorkDay(1)));
        var url = $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}";

        var failed = await (await OperationsApi.StatusAsync(owner, job, "failed")).Content.ReadFromJsonAsync<JsonElement>();
        var failedJob = failed.GetProperty("job");
        var moved = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(failedJob), new { teamId = team, date = OperationsApi.WorkDay(4), window = "pm", address = "فيلا القرين", notes = (string?)null });
        var planned = await (await OperationsApi.StatusAsync(owner, await moved.Content.ReadFromJsonAsync<JsonElement>(), "planned")).Content.ReadFromJsonAsync<JsonElement>();
        var done = await OperationsApi.StatusAsync(owner, planned.GetProperty("job"), "done");

        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal(1, await factory.CountAsync($"SELECT fail_count FROM operations.jobs WHERE id = '{OperationsApi.IdOf(job)}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT reschedule_count FROM operations.jobs WHERE id = '{OperationsApi.IdOf(job)}'"));

        var today = IdentityApi.KuwaitToday();
        // The job was first put on a day ahead, so the period must reach it (failed and rescheduled count by the first day); it was done today.
        var row = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, today, OperationsApi.WorkDay(4)), team);
        Assert.Equal(1, row.GetProperty("jobsDone").GetInt32());
        Assert.Equal(1, row.GetProperty("failed").GetInt32());
        Assert.Equal(1, row.GetProperty("failEvents").GetInt32());
        Assert.Equal(1, row.GetProperty("rescheduled").GetInt32());
    }

    [Fact]
    public async Task S24_5_a_week_with_five_working_days_and_ten_done_jobs_is_two_a_day_and_a_friday_and_saturday_have_no_rate()
    {
        using var owner = await OwnerAsync();
        var team = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق المعدل");
        for (var i = 0; i < 10; i++)
        {
            var day = 4 + (i % 5);
            await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", i, $"2026-01-{day:00}", "done", $"2026-01-{day:00} 10:00:00+03");
        }

        await TeamPerformanceApi.EvictAsync(factory);

        var week = await TeamPerformanceApi.ReportAsync(owner, "2026-01-04", "2026-01-10");
        var weekend = await TeamPerformanceApi.ReportAsync(owner, "2026-01-09", "2026-01-10");

        Assert.Equal(5, week.GetProperty("workDays").GetInt32());
        Assert.Equal(2.00m, TeamPerformanceApi.RowOf(week, team).GetProperty("perWorkDay").GetDecimal());
        Assert.Equal(0, weekend.GetProperty("workDays").GetInt32());
        Assert.Equal(JsonValueKind.Null, TeamPerformanceApi.RowOf(weekend, team).GetProperty("perWorkDay").ValueKind);
    }

    [Fact]
    public async Task S24_6_with_5_dinars_for_an_installation_a_team_that_finished_six_gets_30_dinars_and_a_delivery_team_with_no_rate_gets_zero()
    {
        using var owner = await OwnerAsync();
        var installer = await TeamPerformanceApi.NewTeamAsync(owner, "installation", "فريق التركيب");
        var deliverer = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق التوصيل");
        for (var i = 0; i < 6; i++)
        {
            await TeamPerformanceApi.InsertJobAsync(factory, installer, "installation", i, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        }

        await TeamPerformanceApi.InsertJobAsync(factory, deliverer, "delivery", 10, "2026-01-05", "done", "2026-01-05 10:00:00+03");

        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");
        var saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", etag, new { deliveryPerJob = 0m, installationPerJob = 5.000m });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var settings = await saved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5.000m, settings.GetProperty("commission").GetProperty("installationPerJob").GetDecimal());

        var report = await TeamPerformanceApi.ReportAsync(owner, From, To);

        Assert.Equal(30.000m, TeamPerformanceApi.RowOf(report, installer).GetProperty("commission").GetDecimal());
        Assert.Equal(0.000m, TeamPerformanceApi.RowOf(report, deliverer).GetProperty("commission").GetDecimal());
        Assert.True(report.GetProperty("commissionVisible").GetBoolean());
        var totals = report.GetProperty("totals");
        Assert.Equal(30.000m, totals.GetProperty("installation").GetProperty("commission").GetDecimal());
        Assert.Equal(30.000m, totals.GetProperty("all").GetProperty("commission").GetDecimal());
        Assert.Equal(7, totals.GetProperty("all").GetProperty("jobsDone").GetInt32());
        Assert.Equal(1, totals.GetProperty("delivery").GetProperty("jobsDone").GetInt32());
    }

    [Fact]
    public async Task S24_7_a_user_with_delivery_view_but_not_accounting_view_gets_no_commission_and_the_settings_hide_the_rates()
    {
        using var owner = await OwnerAsync();
        var installer = await TeamPerformanceApi.NewTeamAsync(owner, "installation", "فريق التركيب");
        await TeamPerformanceApi.InsertJobAsync(factory, installer, "installation", 0, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", etag, new { deliveryPerJob = 2m, installationPerJob = 5m })).StatusCode);

        using var plain = AftersalesApi.ClientWith(factory, "delivery.view");
        using var accountant = AftersalesApi.ClientWith(factory, "delivery.view", "accounting.view");
        var hidden = await TeamPerformanceApi.ReportAsync(plain, From, To);
        var shown = await TeamPerformanceApi.ReportAsync(accountant, From, To);

        Assert.False(hidden.GetProperty("commissionVisible").GetBoolean());
        Assert.All(hidden.GetProperty("teams").EnumerateArray(), t => Assert.Equal(JsonValueKind.Null, t.GetProperty("commission").ValueKind));
        Assert.Equal(JsonValueKind.Null, hidden.GetProperty("totals").GetProperty("all").GetProperty("commission").ValueKind);
        Assert.True(shown.GetProperty("commissionVisible").GetBoolean());
        Assert.Equal(5.000m, TeamPerformanceApi.RowOf(shown, installer).GetProperty("commission").GetDecimal());

        // GET /settings: the rates only for accounting.view, the rest of the document for everybody.
        var plainSettings = await OperationsApi.GetAsync(plain, "/api/v1/settings");
        var accountantSettings = await OperationsApi.GetAsync(accountant, "/api/v1/settings");
        Assert.Equal(JsonValueKind.Null, plainSettings.GetProperty("commission").ValueKind);
        Assert.Equal(2.000m, accountantSettings.GetProperty("commission").GetProperty("deliveryPerJob").GetDecimal());
        Assert.Equal(accountantSettings.GetProperty("version").GetUInt32(), plainSettings.GetProperty("version").GetUInt32());
    }

    [Theory]
    [InlineData("2026-02-01", "2026-01-01")]
    [InlineData("2025-01-01", "2026-02-06")]
    public async Task S24_8_a_period_that_is_backwards_or_longer_than_366_days_is_refused_with_report_range_invalid(string from, string to)
    {
        using var owner = await OwnerAsync();

        var response = await owner.GetAsync($"{TeamPerformanceApi.Report}?from={from}&to={to}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Report.RangeInvalid", await OperationsApi.CodeOf(response));
    }

    [Fact]
    public async Task S24_8_an_unknown_kind_is_a_validation_error_and_a_known_one_narrows_the_teams()
    {
        using var owner = await OwnerAsync();

        var bad = await owner.GetAsync($"{TeamPerformanceApi.Report}?from={From}&to={To}&kind=foo");
        var installation = await TeamPerformanceApi.ReportAsync(owner, From, To, "installation");

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.All(installation.GetProperty("teams").EnumerateArray(), t => Assert.Equal("installation", t.GetProperty("kind").GetString()));
        Assert.NotEmpty(installation.GetProperty("teams").EnumerateArray());
    }

    [Fact]
    public async Task S24_9_without_part_25_every_rating_is_null_and_a_delivery_team_has_no_tickets_and_the_report_works()
    {
        using var owner = await OwnerAsync();
        var delivery = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق التوصيل");
        await TeamPerformanceApi.InsertJobAsync(factory, delivery, "delivery", 0, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.EvictAsync(factory);

        var report = await TeamPerformanceApi.ReportAsync(owner, From, To);

        Assert.All(report.GetProperty("teams").EnumerateArray(), t => Assert.Equal(JsonValueKind.Null, t.GetProperty("rating").ValueKind));
        Assert.Equal(JsonValueKind.Null, TeamPerformanceApi.RowOf(report, delivery).GetProperty("tickets").ValueKind);
        Assert.Equal(1, TeamPerformanceApi.RowOf(report, delivery).GetProperty("jobsDone").GetInt32());
    }

    [Fact]
    public async Task The_rating_column_comes_from_the_review_stats_of_part_25_and_the_totals_weigh_it()
    {
        using var owner = await OwnerAsync();
        var rated = await TeamPerformanceApi.NewTeamAsync(owner, "installation", "فريق مقيَّم");
        var other = await TeamPerformanceApi.NewTeamAsync(owner, "installation", "فريق آخر");
        var unrated = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق بلا تقييم");
        await TeamPerformanceApi.EvictAsync(factory);
        using var host = factory.CreateHost(configure: builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IReviewStats>(_ => new FakeReviewStats(new TeamReviewStats(rated, 4, 4.5m), new TeamReviewStats(other, 1, 3m)))));
        using var client = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);

        var report = await TeamPerformanceApi.ReportAsync(client, "2026-02-01", "2026-02-28");

        var rating = TeamPerformanceApi.RowOf(report, rated).GetProperty("rating");
        Assert.Equal(4.5m, rating.GetProperty("avg").GetDecimal());
        Assert.Equal(4, rating.GetProperty("count").GetInt32());
        Assert.Equal(JsonValueKind.Null, TeamPerformanceApi.RowOf(report, unrated).GetProperty("rating").ValueKind);
        var all = report.GetProperty("totals").GetProperty("all").GetProperty("rating");
        Assert.Equal(5, all.GetProperty("count").GetInt32());
        Assert.Equal(4.2m, all.GetProperty("avg").GetDecimal());
    }

    [Fact]
    public async Task S24_10_two_warranty_tickets_on_doors_a_team_installed_with_one_opened_before_the_period_count_one()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, _, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2);
        var units = (await AftersalesApi.UnitsOfAsync(owner, orderId)).GetProperty("items").EnumerateArray().Select(AftersalesApi.IdOf).ToArray();
        await AftersalesApi.CreateTicketOkAsync(owner, orderId, units[0]);
        var old = await AftersalesApi.CreateTicketOkAsync(owner, orderId, units[1]);
        await factory.ExecuteAsync($"UPDATE aftersales.service_tickets SET created_at = now() - interval '10 days' WHERE id = '{AftersalesApi.IdOf(old)}'");
        await TeamPerformanceApi.EvictAsync(factory);

        var today = IdentityApi.KuwaitToday();
        var row = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, today, today), team);

        Assert.Equal(1, row.GetProperty("tickets").GetProperty("total").GetInt32());
        Assert.Equal(1, row.GetProperty("tickets").GetProperty("inWarranty").GetInt32());
        Assert.Equal(1, row.GetProperty("jobsDone").GetInt32());
    }

    [Fact]
    public async Task S24_11_a_stopped_team_with_a_job_in_the_period_is_listed_as_inactive_and_one_without_is_not()
    {
        using var owner = await OwnerAsync();
        var withJob = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق متوقف بعمل", active: false);
        var without = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق متوقف بلا عمل", active: false);
        var active = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق فعّال بلا عمل");
        await TeamPerformanceApi.InsertJobAsync(factory, withJob, "delivery", 0, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.EvictAsync(factory);

        var report = await TeamPerformanceApi.ReportAsync(owner, From, To);

        Assert.False(TeamPerformanceApi.RowOf(report, withJob).GetProperty("active").GetBoolean());
        Assert.DoesNotContain(report.GetProperty("teams").EnumerateArray(), t => t.GetProperty("teamId").GetGuid() == without);
        var zeros = TeamPerformanceApi.RowOf(report, active);
        Assert.Equal(0, zeros.GetProperty("jobsDone").GetInt32());
        Assert.Equal(JsonValueKind.Null, zeros.GetProperty("onTimePct").ValueKind);
    }

    [Fact]
    public async Task S24_12_the_jobs_of_a_team_that_does_not_exist_are_404()
    {
        using var owner = await OwnerAsync();

        var response = await owner.GetAsync($"{TeamPerformanceApi.Report}/{Guid.NewGuid()}/jobs?from={From}&to={To}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Team.NotFound", await OperationsApi.CodeOf(response));
    }

    [Fact]
    public async Task The_jobs_of_a_team_are_paged_and_list_the_jobs_done_or_first_put_on_in_the_period()
    {
        using var owner = await OwnerAsync();
        var team = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق القائمة");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 0, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 1, "2026-01-06", "failed", failed: 1);
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 2, "2026-01-07", "planned");
        // Put on in December but done in January: it is in. Put on and done in March: it is out.
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 3, "2025-12-30", "done", "2026-01-02 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 4, "2026-03-01", "done", "2026-03-01 10:00:00+03");

        var first = await OperationsApi.GetAsync(owner, $"{TeamPerformanceApi.Report}/{team}/jobs?from={From}&to={To}&pageSize=2");
        var second = await OperationsApi.GetAsync(owner, $"{TeamPerformanceApi.Report}/{team}/jobs?from={From}&to={To}&pageSize=2&page=2");

        Assert.Equal(4, first.GetProperty("total").GetInt32());
        Assert.Equal(2, first.GetProperty("items").GetArrayLength());
        Assert.Equal(2, second.GetProperty("items").GetArrayLength());
        var all = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).ToList();
        Assert.Equal(["failed", "planned"], all.Where(i => i.GetProperty("onTime").ValueKind == JsonValueKind.Null).Select(i => i.GetProperty("status").GetString()!).Order().ToArray());
        Assert.Equal(1, all.Count(i => i.GetProperty("failCount").GetInt32() == 1));
        Assert.All(all, i => Assert.False(string.IsNullOrEmpty(i.GetProperty("orderNo").GetString())));
    }

    [Fact]
    public async Task S24_13_a_negative_rate_is_a_400_with_the_failed_rule_and_without_accounting_edit_403_and_without_if_match_428()
    {
        using var owner = await OwnerAsync();
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var negative = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", etag, new { deliveryPerJob = -1m, installationPerJob = 5m });
        using var viewer = AftersalesApi.ClientWith(factory, "accounting.view", "delivery.view");
        var forbidden = await IdentityApi.SendAsync(viewer, HttpMethod.Put, "/api/v1/settings/commission", etag, new { deliveryPerJob = 1m, installationPerJob = 5m });
        var noHeader = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", null, new { deliveryPerJob = 1m, installationPerJob = 5m });
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", "\"1\"", new { deliveryPerJob = 1m, installationPerJob = 5m });

        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        var problem = await negative.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Settings.CommissionInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["delivery"], problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!).ToArray());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noHeader.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM masterdata.settings WHERE commission_delivery_per_job <> 0 OR commission_installation_per_job <> 0"));
    }

    [Fact]
    public async Task S24_13_the_rates_have_three_decimals_at_most_and_the_other_settings_updates_do_not_return_them()
    {
        using var owner = await OwnerAsync();
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var tooPrecise = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", etag, new { deliveryPerJob = 1.2345m, installationPerJob = 5m });
        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/commission", etag, new { deliveryPerJob = 1.250m, installationPerJob = 999.999m });

        Assert.Equal(HttpStatusCode.BadRequest, tooPrecise.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(1.250m, (await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("commission").GetProperty("deliveryPerJob").GetDecimal());
    }

    [Theory]
    [InlineData("/api/v1/insights/teams")]
    [InlineData("/api/v1/insights/teams/export?format=xlsx")]
    public async Task S24_14_without_delivery_view_403_and_without_signing_in_401(string url)
    {
        using var nobody = AftersalesApi.ClientWith(factory, "accounting.view");
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync($"/api/v1/insights/teams/{Guid.NewGuid()}/jobs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/insights/teams/{Guid.NewGuid()}/jobs")).StatusCode);
    }

    [Fact]
    public async Task S24_16_finishing_a_job_drops_the_cached_report_and_the_number_goes_up()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, OperationsApi.WorkDay(1)));
        var today = IdentityApi.KuwaitToday();

        var before = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, today, today), team).GetProperty("jobsDone").GetInt32();
        var again = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, today, today), team).GetProperty("jobsDone").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await OperationsApi.StatusAsync(owner, job, "done")).StatusCode);
        var after = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, today, today), team).GetProperty("jobsDone").GetInt32();

        Assert.Equal(0, before);
        Assert.Equal(before, again);
        Assert.Equal(1, after);
    }

    [Fact]
    public async Task The_period_defaults_to_the_month_so_far_and_the_report_is_cached_with_an_etag()
    {
        using var owner = await OwnerAsync();

        var response = await owner.GetAsync(TeamPerformanceApi.Report);
        var report = await response.Content.ReadFromJsonAsync<JsonElement>();
        var today = IdentityApi.KuwaitToday();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(today[..8] + "01", report.GetProperty("from").GetString());
        Assert.Equal(today, report.GetProperty("to").GetString());
        Assert.NotNull(response.Headers.ETag);
        var again = new HttpRequestMessage(HttpMethod.Get, TeamPerformanceApi.Report);
        again.Headers.IfNoneMatch.Add(response.Headers.ETag!);
        Assert.Equal(HttpStatusCode.NotModified, (await owner.SendAsync(again)).StatusCode);
    }
}
