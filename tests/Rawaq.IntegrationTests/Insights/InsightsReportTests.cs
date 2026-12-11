using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;
using static Rawaq.IntegrationTests.Insights.InsightsApi;

namespace Rawaq.IntegrationTests.Insights;

/// <summary>
/// Spec 09 S9.1 to S9.10 and S9.16, S9.17: every report against an independent port of the front end function it replaces, on the development seed (orders, inspections, jobs), with the
/// edge cases built through the API or the database.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class InsightsReportTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => factory.ResetMasterDataAsync();

    private Task<HttpClient> OwnerAsync() => factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    [Fact]
    public async Task S9_1_the_dashboard_matches_the_front_end_functions_on_the_seed()
    {
        using var owner = await OwnerAsync();
        var today = TodayDate();
        var orders = await OrdersAsync(factory);
        var costs = await UnitCostsAsync(factory);
        var types = await ProductTypesAsync(factory);

        var dash = await GetAsync(owner, $"{Base}/dashboard");

        var counts = StatusCounts(orders, today);
        var statusCounts = dash.GetProperty("statusCounts");
        Assert.Equal(counts["all"], statusCounts.GetProperty("all").GetInt32());
        Assert.Equal(counts["pending"], statusCounts.GetProperty("pending").GetInt32());
        Assert.Equal(counts["in-progress"], statusCounts.GetProperty("inProgress").GetInt32());
        Assert.Equal(counts["completed"], statusCounts.GetProperty("completed").GetInt32());
        Assert.Equal(counts["cancelled"], statusCounts.GetProperty("cancelled").GetInt32());
        Assert.Equal(counts["overdue"], statusCounts.GetProperty("overdue").GetInt32());
        Assert.True(counts["overdue"] >= 2, "the seed has late orders");

        Assert.Equal(StageCounts(orders), dash.GetProperty("stageCounts").EnumerateArray().Select(e => e.GetInt32()));

        var live = orders.Where(o => !o.Cancelled).ToList();
        var sales = live.Sum(o => (double)o.Total);
        var collected = live.Sum(o => (double)o.Paid);
        var revenue = dash.GetProperty("revenue");
        Near(sales, revenue.GetProperty("sales"), "sales");
        Near(collected, revenue.GetProperty("collected"), "collected");
        Near(sales - collected, revenue.GetProperty("outstanding"), "outstanding");
        Assert.Equal((int)Math.Round(collected / sales * 100, MidpointRounding.AwayFromZero), revenue.GetProperty("collectedPct").GetInt32());

        var month = MonthlyRevenue(orders, today.ToString("yyyy-MM", CultureInfo.InvariantCulture), 1).Single();
        Near(month.Sales, dash.GetProperty("revenueMonth").GetProperty("sales"), "month sales");
        Near(month.Collected, dash.GetProperty("revenueMonth").GetProperty("collected"), "month collected");

        var stats = ProfitStats(orders, costs);
        var profit = dash.GetProperty("profit");
        Near(stats.Revenue, profit.GetProperty("revenue"), "profit revenue");
        Near(stats.Cost, profit.GetProperty("cost"), "profit cost");
        Near(stats.Profit, profit.GetProperty("profit"), "profit");
        Assert.True(Math.Abs(stats.MarginPct - profit.GetProperty("marginPct").GetDouble()) < 0.06, "margin");
        Assert.Equal(stats.Costed, profit.GetProperty("ordersCosted").GetInt32());
        Assert.Equal(stats.Missing, profit.GetProperty("ordersMissingCost").GetInt32());

        var activeTypes = (await factory.ScalarAsync("SELECT string_agg(code, ',' ORDER BY sort_order, code) FROM masterdata.lookups WHERE kind = 'door-type' AND active")).Split(',');
        var byType = live.SelectMany(o => o.Items).GroupBy(i => types[i.ProductId]).ToDictionary(g => g.Key, g => g.Sum(i => i.Qty * (double)i.UnitPrice));
        var typeTotal = activeTypes.Sum(t => byType.GetValueOrDefault(t));
        var rows = dash.GetProperty("salesByType").EnumerateArray().ToList();
        Assert.Equal(activeTypes, rows.Select(r => r.GetProperty("type").GetString()));
        for (var i = 0; i < rows.Count; i++)
        {
            Near(byType.GetValueOrDefault(activeTypes[i]), rows[i].GetProperty("value"), activeTypes[i]);
            Assert.Equal(typeTotal == 0 ? 0 : (int)Math.Round(byType.GetValueOrDefault(activeTypes[i]) / typeTotal * 100, MidpointRounding.AwayFromZero), rows[i].GetProperty("pct").GetInt32());
        }

        var overdue = OverdueOrders(orders, today);
        Assert.Equal(overdue.Count, dash.GetProperty("overdue").GetProperty("count").GetInt32());
        Assert.Equal(overdue.Take(5).Select(o => o.No), dash.GetProperty("overdue").GetProperty("top").EnumerateArray().Select(o => o.GetProperty("orderNo").GetString()));
        var late = dash.GetProperty("overdue").GetProperty("top")[0];
        Assert.Equal(today.DayNumber - overdue[0].DueDate.DayNumber, late.GetProperty("lateDays").GetInt32());
        Assert.Equal(overdue[0].Stage, late.GetProperty("stage").GetInt32());
        Near((double)(overdue[0].Total - overdue[0].Paid), late.GetProperty("due"), "late due");

        var soon = DueWithin(orders, 7, today);
        Assert.Equal(soon.Count, dash.GetProperty("dueSoon").GetProperty("count").GetInt32());
        Assert.Equal(soon.Take(5).Select(o => o.No), dash.GetProperty("dueSoon").GetProperty("top").EnumerateArray().Select(o => o.GetProperty("orderNo").GetString()));

        var live4 = orders.Where(o => o.Active && o.Stage < 4).ToList();
        var next = live4.Where(o => o.DueDate >= today).OrderBy(o => o.DueDate).ThenBy(o => o.No, StringComparer.Ordinal)
            .Concat(live4.Where(o => o.DueDate < today).OrderByDescending(o => o.DueDate).ThenBy(o => o.No, StringComparer.Ordinal)).First();
        Assert.Equal(next.No, dash.GetProperty("nextDue").GetProperty("orderNo").GetString());
        Assert.Equal(next.Id, dash.GetProperty("nextDue").GetProperty("orderId").GetGuid());
    }

    [Fact]
    public async Task S9_1_the_low_stock_block_lists_the_active_items_at_or_below_their_minimum()
    {
        using var owner = await OwnerAsync();
        var items = (await StockAsync(owner)).ToList();
        var low = items.Where(i => i.Active && i.Qty <= i.MinQty).ToList();

        var block = (await GetAsync(owner, $"{Base}/dashboard")).GetProperty("lowStock");

        Assert.Equal(low.Count, block.GetProperty("count").GetInt32());
        Assert.Equal(low.Count(i => i.Qty <= 0), block.GetProperty("out").GetInt32());
        var top = block.GetProperty("top").EnumerateArray().ToList();
        Assert.Equal(Math.Min(6, low.Count), top.Count);
        Assert.All(top, t => Assert.Contains(t.GetProperty("level").GetString(), new[] { "low", "out" }));
        Assert.Equal(top.Select(t => t.GetProperty("level").GetString()).OrderBy(l => l == "out" ? 0 : 1), top.Select(t => t.GetProperty("level").GetString()));
        Assert.Equal("out", top[0].GetProperty("level").GetString());
    }

    [Fact]
    public async Task S9_2_a_cancelled_order_is_in_no_report_and_its_payments_are_not_collected()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var thisMonth = TodayDate().ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var before = await GetAsync(owner, $"{Base}/dashboard");
        var monthlyBefore = await GetAsync(owner, $"{Base}/revenue/monthly");
        var agingBefore = await GetAsync(owner, $"{Base}/receivables-aging");
        var profitBefore = await GetAsync(owner, $"{Base}/profit?period=all");

        var order = await NewOrderAsync(owner, products, 400m);
        var id = OrdersApi.IdOf(order);
        var paid = await OrdersApi.PayAsync(owner, id, OrdersApi.Etag(order), 150m);
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        var during = await GetAsync(owner, $"{Base}/dashboard");
        Near(before.GetProperty("revenue").GetProperty("sales").GetDouble() + 400, during.GetProperty("revenue").GetProperty("sales"), "sales with the new order");
        Near(before.GetProperty("revenue").GetProperty("collected").GetDouble() + 150, during.GetProperty("revenue").GetProperty("collected"), "collected with the payment");

        var cancel = await OrdersApi.CancelAsync(owner, id, OrdersApi.EtagOf(paid));
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        var after = await GetAsync(owner, $"{Base}/dashboard");
        Near(before.GetProperty("revenue").GetProperty("sales").GetDouble(), after.GetProperty("revenue").GetProperty("sales"), "sales");
        Near(before.GetProperty("revenue").GetProperty("collected").GetDouble(), after.GetProperty("revenue").GetProperty("collected"), "collected");
        Near(before.GetProperty("revenueMonth").GetProperty("sales").GetDouble(), after.GetProperty("revenueMonth").GetProperty("sales"), "month sales");
        Near(before.GetProperty("revenueMonth").GetProperty("collected").GetDouble(), after.GetProperty("revenueMonth").GetProperty("collected"), "month collected");
        Assert.Equal(before.GetProperty("statusCounts").GetProperty("cancelled").GetInt32() + 1, after.GetProperty("statusCounts").GetProperty("cancelled").GetInt32());
        var monthlyAfter = await GetAsync(owner, $"{Base}/revenue/monthly");
        Assert.Equal(monthlyBefore.GetRawText(), monthlyAfter.GetRawText());
        Assert.Equal(agingBefore.GetRawText(), (await GetAsync(owner, $"{Base}/receivables-aging")).GetRawText());
        Assert.Equal(profitBefore.GetRawText(), (await GetAsync(owner, $"{Base}/profit?period=all")).GetRawText());
        Assert.Equal(thisMonth, monthlyAfter[11].GetProperty("month").GetString());
    }

    [Fact]
    public async Task S9_3_the_monthly_series_has_exactly_the_requested_points_even_for_empty_months()
    {
        using var owner = await OwnerAsync();
        var orders = await OrdersAsync(factory);
        var thisMonth = TodayDate().ToString("yyyy-MM", CultureInfo.InvariantCulture);

        var year = (await GetAsync(owner, $"{Base}/revenue/monthly")).EnumerateArray().ToList();
        var far = (await GetAsync(owner, $"{Base}/revenue/monthly?months=36&end=2020-02")).EnumerateArray().ToList();
        var one = (await GetAsync(owner, $"{Base}/revenue/monthly?months=1")).EnumerateArray().ToList();

        Assert.Equal(12, year.Count);
        Assert.Equal(thisMonth, year[^1].GetProperty("month").GetString());
        var expected = MonthlyRevenue(orders, thisMonth, 12);
        for (var i = 0; i < 12; i++)
        {
            Assert.Equal(expected[i].Month, year[i].GetProperty("month").GetString());
            Near(expected[i].Sales, year[i].GetProperty("sales"), expected[i].Month);
            Near(expected[i].Collected, year[i].GetProperty("collected"), expected[i].Month);
        }

        Assert.Equal(36, far.Count);
        Assert.Equal("2020-02", far[^1].GetProperty("month").GetString());
        Assert.Equal("2017-03", far[0].GetProperty("month").GetString());
        Assert.All(far, p => Assert.Equal(0, p.GetProperty("sales").GetDecimal()));
        Assert.Single(one);
    }

    [Theory]
    [InlineData("months=0")]
    [InlineData("months=37")]
    [InlineData("end=2026-13")]
    [InlineData("end=garbage")]
    public async Task S9_3_a_bad_month_window_is_a_400(string query)
    {
        using var owner = await OwnerAsync();

        var response = await owner.GetAsync($"{Base}/revenue/monthly?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task S9_4_sales_land_in_the_order_month_and_collections_in_the_payment_month()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var today = TodayDate();
        var lastMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        var baseline = (await GetAsync(owner, $"{Base}/revenue/monthly")).EnumerateArray().ToList();

        var order = await NewOrderAsync(owner, products, 700m);
        var id = OrdersApi.IdOf(order);
        await SetOrderDateAsync(factory, id, lastMonth.AddDays(4));
        await factory.ExecuteAsync($"INSERT INTO sales.order_payments (id, order_id, receipt_no, amount, paid_on, method, created_at) VALUES (gen_random_uuid(), '{id}', 'RCT-9999-00001', 300, '{today:yyyy-MM-dd}', 'cash', now()), (gen_random_uuid(), '{id}', 'RCT-9999-00002', 100, '{lastMonth.AddDays(6):yyyy-MM-dd}', 'cash', now())");
        await factory.ExecuteAsync($"UPDATE sales.orders SET paid = 400 WHERE id = '{id}'");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["orders", "reports"]);

        var after = (await GetAsync(owner, $"{Base}/revenue/monthly")).EnumerateArray().ToList();

        Near(baseline[10].GetProperty("sales").GetDouble() + 700, after[10].GetProperty("sales"), "sales in the order month");
        Near(baseline[11].GetProperty("sales").GetDouble(), after[11].GetProperty("sales"), "no sales in the payment month");
        Near(baseline[10].GetProperty("collected").GetDouble() + 100, after[10].GetProperty("collected"), "the early payment");
        Near(baseline[11].GetProperty("collected").GetDouble() + 300, after[11].GetProperty("collected"), "the late payment");
    }

    [Fact]
    public async Task S9_5_the_profit_report_matches_the_front_end_and_an_order_without_a_cost_is_only_counted_as_missing()
    {
        using var owner = await OwnerAsync();
        var orders = await OrdersAsync(factory);
        var types = await ProductTypesAsync(factory);
        var costs = await UnitCostsAsync(factory);
        var today = TodayDate();

        var report = await GetAsync(owner, $"{Base}/profit?period=all");

        var expected = ProfitStats(orders, costs);
        Assert.Equal("all", report.GetProperty("period").GetString());
        Assert.Equal(JsonValueKind.Null, report.GetProperty("from").ValueKind);
        var stats = report.GetProperty("stats");
        Near(expected.Revenue, stats.GetProperty("revenue"), "revenue");
        Near(expected.Cost, stats.GetProperty("cost"), "cost");
        Near(expected.Profit, stats.GetProperty("profit"), "profit");
        Assert.Equal(expected.Costed, stats.GetProperty("ordersCosted").GetInt32());
        Assert.Equal(expected.Missing, stats.GetProperty("ordersMissingCost").GetInt32());

        var byType = GroupProfit(orders, costs, (_, i) => types[i.ProductId]);
        var rows = report.GetProperty("byType").EnumerateArray().ToList();
        Assert.Equal(byType.Select(r => r.Key), rows.Select(r => r.GetProperty("key").GetString()));
        for (var i = 0; i < byType.Count; i++)
        {
            Assert.Equal(byType[i].Qty, rows[i].GetProperty("qty").GetInt64());
            Near(byType[i].Revenue, rows[i].GetProperty("revenue"), byType[i].Key);
            Near(byType[i].Cost, rows[i].GetProperty("cost"), byType[i].Key);
            Near(byType[i].Revenue - byType[i].Cost, rows[i].GetProperty("profit"), byType[i].Key);
        }

        var byCustomer = GroupProfit(orders, costs, (o, _) => o.CustomerId.ToString()).Take(8).ToList();
        var customers = report.GetProperty("byCustomer").EnumerateArray().ToList();
        Assert.Equal(byCustomer.Select(r => r.Key), customers.Select(r => r.GetProperty("key").GetString()));
        Assert.All(customers, c => Assert.False(string.IsNullOrEmpty(c.GetProperty("customerName").GetString())));
        Near(byCustomer[0].Revenue, customers[0].GetProperty("revenue"), "top customer");

        // Drop the cost profile of the product with the most lines: its orders leave the stats and count as missing, while the other lines of those orders still feed the groups.
        var product = orders.Where(o => !o.Cancelled).SelectMany(o => o.Items).GroupBy(i => i.ProductId).OrderByDescending(g => g.Count()).First().Key;
        await factory.ExecuteAsync($"DELETE FROM catalog.cost_profiles WHERE product_id = '{product}'");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["cost-profiles", "reports"]);
        var costs2 = await UnitCostsAsync(factory);
        var expected2 = ProfitStats(orders, costs2);

        var report2 = await GetAsync(owner, $"{Base}/profit?period=all&customerLimit=3");

        Assert.True(expected2.Missing > expected.Missing);
        Assert.Equal(expected2.Missing, report2.GetProperty("stats").GetProperty("ordersMissingCost").GetInt32());
        Assert.Equal(expected2.Costed, report2.GetProperty("stats").GetProperty("ordersCosted").GetInt32());
        Near(expected2.Revenue, report2.GetProperty("stats").GetProperty("revenue"), "revenue without the product");
        var byType2 = GroupProfit(orders, costs2, (_, i) => types[i.ProductId]);
        Assert.Equal(byType2.Sum(r => r.Revenue), report2.GetProperty("byType").EnumerateArray().Sum(r => r.GetProperty("revenue").GetDouble()), 2);
        Assert.Equal(3, report2.GetProperty("byCustomer").GetArrayLength());
        _ = today;
    }

    [Fact]
    public async Task S9_5_the_periods_filter_on_the_order_date()
    {
        using var owner = await OwnerAsync();
        var orders = await OrdersAsync(factory);
        var costs = await UnitCostsAsync(factory);
        var today = TodayDate();

        foreach (var (period, start) in new[] { ("month", new DateOnly(today.Year, today.Month, 1)), ("d30", today.AddDays(-30)), ("year", new DateOnly(today.Year, 1, 1)) })
        {
            var report = await GetAsync(owner, $"{Base}/profit?period={period}");
            var expected = ProfitStats(orders.Where(o => o.OrderDate >= start), costs);

            Assert.Equal(period, report.GetProperty("period").GetString());
            Assert.Equal(start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), report.GetProperty("from").GetString());
            Near(expected.Revenue, report.GetProperty("stats").GetProperty("revenue"), period + " revenue");
            Near(expected.Cost, report.GetProperty("stats").GetProperty("cost"), period + " cost");
            Assert.Equal(expected.Costed, report.GetProperty("stats").GetProperty("ordersCosted").GetInt32());
        }

        var byDefault = await GetAsync(owner, $"{Base}/profit");
        Assert.Equal("month", byDefault.GetProperty("period").GetString());
    }

    [Fact]
    public async Task S9_6_an_unknown_period_or_customer_limit_is_a_400()
    {
        using var owner = await OwnerAsync();

        var period = await owner.GetAsync($"{Base}/profit?period=foo");
        var zero = await owner.GetAsync($"{Base}/profit?customerLimit=0");
        var big = await owner.GetAsync($"{Base}/profit?customerLimit=51");

        Assert.Equal(HttpStatusCode.BadRequest, period.StatusCode);
        Assert.Equal("Insights.InvalidPeriod", await CodeOf(period));
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, big.StatusCode);
    }

    [Fact]
    public async Task S9_7_receivables_age_from_the_order_date_and_a_paid_order_does_not_show()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var today = TodayDate();
        var customer = 5;
        var customerId = Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(customer);
        var baseline = await GetAsync(owner, $"{Base}/receivables-aging");
        double Cell(JsonElement report, string field) =>
            report.GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("customerId").GetGuid() == customerId).Select(r => r.GetProperty(field).GetDouble()).DefaultIfEmpty(0).Single();

        var aged = await NewOrderAsync(owner, products, 100m, customer);
        await SetOrderDateAsync(factory, OrdersApi.IdOf(aged), today.AddDays(-45));
        var settled = await NewOrderAsync(owner, products, 250m, customer);
        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(settled), OrdersApi.Etag(settled), 250m);
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        await SetOrderDateAsync(factory, OrdersApi.IdOf(settled), today.AddDays(-45));

        var after = await GetAsync(owner, $"{Base}/receivables-aging");

        Near(Cell(baseline, "b60") + 100, Cell(after, "b60"), "b60");
        Near(Cell(baseline, "b30") , Cell(after, "b30"), "b30");
        Near(Cell(baseline, "b90") , Cell(after, "b90"), "b90");
        Near(Cell(baseline, "total") + 100, Cell(after, "total"), "total");
    }

    [Fact]
    public async Task S9_7_the_aging_report_matches_the_front_end_on_the_seed()
    {
        using var owner = await OwnerAsync();
        var orders = await OrdersAsync(factory);
        var expected = Aging(orders, TodayDate());

        var report = await GetAsync(owner, $"{Base}/receivables-aging");

        var rows = report.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(expected.Select(r => r.Customer), rows.Select(r => r.GetProperty("customerId").GetGuid()));
        for (var i = 0; i < expected.Count; i++)
        {
            Near(expected[i].B30, rows[i].GetProperty("b30"), "b30");
            Near(expected[i].B60, rows[i].GetProperty("b60"), "b60");
            Near(expected[i].B90, rows[i].GetProperty("b90"), "b90");
            Near(expected[i].Total, rows[i].GetProperty("total"), "total");
        }

        Near(expected.Sum(r => r.B30), report.GetProperty("totals").GetProperty("b30"), "totals b30");
        Near(expected.Sum(r => r.B60), report.GetProperty("totals").GetProperty("b60"), "totals b60");
        Near(expected.Sum(r => r.B90), report.GetProperty("totals").GetProperty("b90"), "totals b90");
        Near(expected.Sum(r => r.Total), report.GetProperty("totals").GetProperty("total"), "totals total");
        Assert.True(expected.Count > 0);
    }

    [Fact]
    public async Task S9_8_the_first_pass_yield_on_the_quality_seed_is_five_of_nine()
    {
        using var owner = await OwnerAsync();

        var report = await GetAsync(owner, $"{Base}/quality");

        var kpis = report.GetProperty("kpis");
        Assert.Equal(12, kpis.GetProperty("total").GetInt32());
        Assert.Equal(56, kpis.GetProperty("firstPassYield").GetInt32());
        Assert.Equal(8, kpis.GetProperty("passes").GetInt32());
        Assert.Equal(3, kpis.GetProperty("reworks").GetInt32());
        Assert.Equal(1, kpis.GetProperty("rejects").GetInt32());
    }

    [Fact]
    public async Task S9_8_a_period_narrows_the_first_inspection_and_the_counts_and_a_backwards_one_is_a_400()
    {
        using var owner = await OwnerAsync();
        var today = TodayDate();
        var from = today.AddDays(-7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var expectedTotal = await factory.CountAsync($"SELECT count(*) FROM operations.inspections WHERE inspection_date >= '{from}'");

        var report = await GetAsync(owner, $"{Base}/quality?from={from}");
        var backwards = await owner.GetAsync($"{Base}/quality?from=2026-12-31&to=2026-01-01");

        Assert.Equal(expectedTotal, report.GetProperty("kpis").GetProperty("total").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
    }

    [Fact]
    public async Task S9_9_the_pareto_has_the_two_most_frequent_failed_checks_on_top()
    {
        using var owner = await OwnerAsync();

        var pareto = (await GetAsync(owner, $"{Base}/quality")).GetProperty("pareto").EnumerateArray().ToList();

        Assert.Equal(["surf-clean", "hw-hinges"], pareto.Take(2).Select(p => p.GetProperty("itemCode").GetString()));
        Assert.All(pareto.Take(2), p =>
        {
            Assert.Equal(2, p.GetProperty("count").GetInt32());
            Assert.Equal(100, p.GetProperty("pct").GetInt32());
        });
        Assert.All(pareto.Skip(2), p => Assert.Equal(50, p.GetProperty("pct").GetInt32()));
        Assert.Equal(6, pareto.Count);
        var surface = pareto[0];
        Assert.Equal("surface", surface.GetProperty("category").GetString());
        Assert.False(string.IsNullOrEmpty(surface.GetProperty("ar").GetString()));
        Assert.False(string.IsNullOrEmpty(surface.GetProperty("en").GetString()));
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM operations.inspection_results WHERE NOT pass"), pareto.Sum(p => p.GetProperty("count").GetInt32()));
    }

    [Fact]
    public async Task S9_9_a_deactivated_check_item_still_shows_in_the_pareto()
    {
        using var owner = await OwnerAsync();
        await factory.ExecuteAsync("UPDATE masterdata.lookups SET active = false WHERE kind = 'check-item' AND code = 'surf-clean'");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["lookups", "master-data", "reports"]);

        var pareto = (await GetAsync(owner, $"{Base}/quality")).GetProperty("pareto").EnumerateArray().ToList();

        Assert.Contains("surf-clean", pareto.Select(p => p.GetProperty("itemCode").GetString()));
    }

    [Fact]
    public async Task S9_10_the_week_starts_on_sunday_and_open_includes_the_jobs_on_the_way()
    {
        using var owner = await OwnerAsync();
        var today = TodayDate();
        var sunday = today.AddDays(-(int)today.DayOfWeek);
        var weekEnd = sunday.AddDays(6);

        var report = await GetAsync(owner, $"{Base}/delivery");

        Assert.Equal(sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), report.GetProperty("weekStart").GetString());
        Assert.Equal(DayOfWeek.Sunday, DateOnly.ParseExact(report.GetProperty("weekStart").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayOfWeek);
        Assert.Equal(await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE job_date = '{today:yyyy-MM-dd}'"), report.GetProperty("today").GetInt64());
        Assert.Equal(await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE job_date BETWEEN '{sunday:yyyy-MM-dd}' AND '{weekEnd:yyyy-MM-dd}'"), report.GetProperty("week").GetInt64());
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'failed'"), report.GetProperty("failed").GetInt64());
        var planned = await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'planned'");
        var onTheWay = await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'on-the-way'");
        Assert.True(onTheWay > 0, "the seed has a job on the way");
        Assert.Equal(planned + onTheWay, report.GetProperty("open").GetInt64());
    }

    [Fact]
    public async Task S9_10_a_named_date_moves_the_day_and_the_week()
    {
        using var owner = await OwnerAsync();
        var day = TodayDate().AddDays(-20);
        var sunday = day.AddDays(-(int)day.DayOfWeek);

        var report = await GetAsync(owner, $"{Base}/delivery?date={day:yyyy-MM-dd}");

        Assert.Equal(sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), report.GetProperty("weekStart").GetString());
        Assert.Equal(await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE job_date = '{day:yyyy-MM-dd}'"), report.GetProperty("today").GetInt64());
        Assert.Equal(await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE job_date BETWEEN '{sunday:yyyy-MM-dd}' AND '{sunday.AddDays(6):yyyy-MM-dd}'"), report.GetProperty("week").GetInt64());
    }

    [Fact]
    public async Task S9_16_a_payment_shows_in_the_dashboard_at_once()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await NewOrderAsync(owner, products, 500m);
        var first = await GetAsync(owner, $"{Base}/dashboard");
        var monthly = await GetAsync(owner, $"{Base}/revenue/monthly");

        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 120m);
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        var second = await GetAsync(owner, $"{Base}/dashboard");
        var monthly2 = await GetAsync(owner, $"{Base}/revenue/monthly");

        Near(first.GetProperty("revenue").GetProperty("collected").GetDouble() + 120, second.GetProperty("revenue").GetProperty("collected"), "collected");
        Near(monthly[11].GetProperty("collected").GetDouble() + 120, monthly2[11].GetProperty("collected"), "this month");
    }

    [Fact]
    public async Task S9_17_two_instances_on_the_same_redis_see_a_change_made_on_the_first()
    {
        await using var hostB = factory.CreateHost();
        using var a = await OwnerAsync();
        using var b = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: hostB);
        var products = await OrdersApi.ProductsAsync(a);
        var order = await NewOrderAsync(a, products, 300m);
        var seenByB = (await GetAsync(b, $"{Base}/dashboard")).GetProperty("revenue").GetProperty("collected").GetDouble();
        await Task.Delay(300);

        var paid = await OrdersApi.PayAsync(a, OrdersApi.IdOf(order), OrdersApi.Etag(order), 75m);
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var now = seenByB;
        while (watch.Elapsed < TimeSpan.FromSeconds(3) && Math.Abs(now - (seenByB + 75)) > 0.001)
        {
            now = (await GetAsync(b, $"{Base}/dashboard")).GetProperty("revenue").GetProperty("collected").GetDouble();
            await Task.Delay(50);
        }

        Assert.Equal(seenByB + 75, now, 3);
    }

    [Fact]
    public async Task The_report_answers_carry_an_etag_and_a_matching_if_none_match_is_a_304()
    {
        using var owner = await OwnerAsync();

        foreach (var url in new[] { "dashboard", "revenue/monthly", "profit", "receivables-aging", "quality", "delivery" })
        {
            var first = await owner.GetAsync($"{Base}/{url}");
            var etag = first.Headers.ETag!.Tag;
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Base}/{url}");
            request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(etag));
            var second = await owner.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.StartsWith("\"h-", etag, StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
            Assert.Equal(etag, second.Headers.ETag!.Tag);
        }
    }

    [Fact]
    public async Task The_reports_need_their_permissions()
    {
        var dashboardOnly = Guid.CreateVersion7();
        var nobody = Guid.CreateVersion7();
        factory.Permissions.Grant(dashboardOnly, "dashboard.view");
        using var allowed = factory.ClientFor(dashboardOnly);
        using var denied = factory.ClientFor(nobody);
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Base}/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync($"{Base}/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await allowed.GetAsync($"{Base}/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await allowed.GetAsync($"{Base}/revenue/monthly")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await allowed.GetAsync($"{Base}/profit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await allowed.GetAsync($"{Base}/receivables-aging")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await allowed.GetAsync($"{Base}/quality")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await allowed.GetAsync($"{Base}/delivery")).StatusCode);
    }
}
