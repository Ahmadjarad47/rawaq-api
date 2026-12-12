using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Catalog;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MarginWatch;

/// <summary>S23.5 to S23.10, S23.13 and S23.16 to S23.20: which lines the margin watch lists and how it costs them (R1 to R8, R14, R17).</summary>
[Collection(ApiCollection.Name)]
public sealed class MarginWatchTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => MarginApi.ResetAsync(factory);

    public Task DisposeAsync() => MarginApi.CleanUpAsync(factory);

    private async Task<HttpClient> OwnerAsync() => await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    /// <summary>A door that costs <paramref name="cost"/> (one item, quantity <paramref name="cost"/> / 2 at 2.000 each) and is sold at <paramref name="price"/>.</summary>
    private static async Task<(Guid Product, Guid Item)> CostedProductAsync(HttpClient owner, string name, decimal price, decimal cost)
    {
        var item = await MarginApi.ItemAsync(owner, name + " مادة", 2.000m);
        var product = await MarginApi.ProductAsync(owner, name, price);
        await MarginApi.SetBomAsync(owner, product, (item, cost / 2m, 0m, null, false));
        return (product, item);
    }

    [Fact]
    public async Task S23_5_a_30_percent_quote_is_not_listed_until_a_material_price_pulls_it_to_20_then_it_is_listed_with_its_driver_and_the_margin_before()
    {
        using var owner = await OwnerAsync();
        var a = await MarginApi.ItemAsync(owner, "مادة أ", 2.000m);
        var b = await MarginApi.ItemAsync(owner, "مادة ب", 1.000m);
        var product = await MarginApi.ProductAsync(owner, "Margin Door", 100m);
        await MarginApi.SetBomAsync(owner, product, (a, 30m, 0m, null, false), (b, 10m, 0m, null, false));
        var no = await MarginApi.QuoteAsync(factory, product);
        Assert.False(MarginApi.Has(await MarginApi.ListAsync(owner), no));
        var pricesBefore = await factory.ScalarAsync("SELECT string_agg(unit_price::text, ',') FROM sales.quote_lines");

        await MarginApi.ChangeCostAsync(owner, a, "مادة أ", 2.500m);

        var list = await MarginApi.ListAsync(owner);
        var row = MarginApi.RowOf(list, no);
        Assert.Equal("quote", row.GetProperty("kind").GetString());
        Assert.Equal(100m, row.GetProperty("price").GetDecimal());
        Assert.Equal(85m, row.GetProperty("unitCost").GetDecimal());
        Assert.Equal(15m, row.GetProperty("margin").GetDecimal());
        Assert.Equal(30m, row.GetProperty("marginBefore").GetDecimal());
        Assert.Equal(25m, row.GetProperty("minMargin").GetDecimal());
        Assert.Equal(10m, row.GetProperty("lossKwd").GetDecimal());
        Assert.Equal("materials", row.GetProperty("reason").GetString());
        var driver = Assert.Single(row.GetProperty("drivers").EnumerateArray());
        Assert.Equal(a, driver.GetProperty("stockItemId").GetGuid());
        Assert.Equal(2.000m, driver.GetProperty("oldCost").GetDecimal());
        Assert.Equal(2.500m, driver.GetProperty("newCost").GetDecimal());
        Assert.Equal(15m, driver.GetProperty("impactPerDoor").GetDecimal());
        Assert.Equal("manual", driver.GetProperty("source").GetString());

        // S23.20 (R17): reading the watch never touches a price.
        Assert.Equal(pricesBefore, await factory.ScalarAsync("SELECT string_agg(unit_price::text, ',') FROM sales.quote_lines"));
    }

    [Fact]
    public async Task S23_6_only_new_and_contacted_quotes_and_orders_in_the_measure_stage_are_watched()
    {
        using var owner = await OwnerAsync();
        var (product, _) = await CostedProductAsync(owner, "Watched Door", 60m, 50m);
        var quotes = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            quotes.Add(await MarginApi.QuoteAsync(factory, product));
        }

        var orders = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            orders.Add(await MarginApi.OrderAsync(owner, product, 60m));
        }

        await factory.ExecuteAsync($"UPDATE sales.quotes SET status = 'contacted' WHERE no = '{quotes[1]}'");
        await factory.ExecuteAsync($"UPDATE sales.quotes SET status = 'lost', follow_up_at = NULL WHERE no = '{quotes[2]}'");
        await factory.ExecuteAsync($"UPDATE sales.quotes SET status = 'converted', follow_up_at = NULL, order_id = (SELECT id FROM sales.orders WHERE order_no = '{orders[0]}') WHERE no = '{quotes[3]}'");
        await factory.ExecuteAsync($"UPDATE sales.orders SET stage = 1, status = 'in-progress' WHERE order_no = '{orders[1]}'");
        await factory.ExecuteAsync($"UPDATE sales.orders SET status = 'cancelled' WHERE order_no = '{orders[2]}'");
        await factory.ExecuteAsync($"UPDATE sales.orders SET stage = 5, status = 'completed' WHERE order_no = '{orders[3]}'");
        await MarginApi.EvictAsync(factory);

        var list = await MarginApi.ListAsync(owner);

        Assert.Equal(
            [orders[0], quotes[0], quotes[1]],
            list.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("docNo").GetString()).Order(StringComparer.Ordinal));
        Assert.Equal("contacted", MarginApi.RowOf(list, quotes[1]).GetProperty("status").GetString());
        Assert.Equal(0, MarginApi.RowOf(list, orders[0]).GetProperty("stage").GetInt32());
    }

    [Fact]
    public async Task S23_7_a_colour_with_its_own_lines_costs_from_those_lines_and_a_colour_without_any_averages_the_colours()
    {
        using var owner = await OwnerAsync();
        var profile = await MarginApi.ItemAsync(owner, "بروفايل", 1.000m);
        var white = await MarginApi.ItemAsync(owner, "فيلم أبيض", 3.000m);
        var oak = await MarginApi.ItemAsync(owner, "فيلم بلوط", 5.000m);
        var product = await MarginApi.ProductAsync(owner, "Colour Door", 65m, ["white", "oak"]);
        await MarginApi.SetBomAsync(owner, product, (profile, 20m, 0m, null, false), (white, 10m, 0m, "white", false), (oak, 10m, 0m, "oak", false));
        var whiteQuote = await MarginApi.QuoteAsync(factory, product, "white");
        var oakQuote = await MarginApi.QuoteAsync(factory, product, "oak");
        var plainOrder = await MarginApi.OrderAsync(owner, product, 65m, color: null);

        var list = await MarginApi.ListAsync(owner);

        Assert.Equal(50m, MarginApi.RowOf(list, whiteQuote).GetProperty("unitCost").GetDecimal());
        Assert.Equal(70m, MarginApi.RowOf(list, oakQuote).GetProperty("unitCost").GetDecimal());
        Assert.Equal(60m, MarginApi.RowOf(list, plainOrder).GetProperty("unitCost").GetDecimal());
    }

    [Fact]
    public async Task S23_8_a_door_with_twice_the_area_doubles_the_lines_that_scale_with_the_area_and_nothing_else()
    {
        using var owner = await OwnerAsync();
        var scaled = await MarginApi.ItemAsync(owner, "مادة بالمساحة", 2.000m);
        var fixedItem = await MarginApi.ItemAsync(owner, "مادة ثابتة", 1.000m);
        var product = await MarginApi.ProductAsync(owner, "Area Door", 50m, width: 60, height: 180);
        await MarginApi.SetBomAsync(owner, product, (scaled, 10m, 0m, null, true), (fixedItem, 5m, 0m, null, false));
        var reference = await MarginApi.OrderAsync(owner, product, 50m, width: 60, height: 180);
        var big = await MarginApi.OrderAsync(owner, product, 50m, width: 120, height: 180);

        var list = await MarginApi.ListAsync(owner);

        // At the product's own size the door costs 10 x 2 + 5 = 25 (a 50% margin, not listed); at twice the area 20 x 2 + 5 = 45 (10%).
        Assert.False(MarginApi.Has(list, reference));
        var row = MarginApi.RowOf(list, big);
        Assert.Equal(45m, row.GetProperty("unitCost").GetDecimal());
        Assert.Equal(10m, row.GetProperty("margin").GetDecimal());
        Assert.Equal(120, row.GetProperty("width").GetInt32());
    }

    [Fact]
    public async Task S23_9_a_product_with_no_bom_and_no_cost_profile_is_not_listed_and_is_counted_as_uncosted()
    {
        using var owner = await OwnerAsync();
        var product = await MarginApi.ProductAsync(owner, "Uncosted Door", 10m);
        var no = await MarginApi.OrderAsync(owner, product, 10m);

        var list = await MarginApi.ListAsync(owner);
        var summary = await MarginApi.SummaryAsync(owner);

        Assert.False(MarginApi.Has(list, no));
        Assert.Equal(1, summary.GetProperty("uncosted").GetInt32());
        Assert.Equal(0, summary.GetProperty("below").GetInt32());
    }

    [Fact]
    public async Task A_product_with_only_a_cost_profile_is_costed_from_it_with_its_labour_and_overhead()
    {
        using var owner = await OwnerAsync();
        var product = await MarginApi.ProductAsync(owner, "Profile Door", 100m);
        var put = await CatalogApi.PutCostAsync(owner, product, 50m, 20m, 10m);
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        var no = await MarginApi.OrderAsync(owner, product, 100m);

        var row = MarginApi.RowOf(await MarginApi.ListAsync(owner), no);

        // (50 + 20) x 1.10 = 77: a 23% margin, under the 25% limit.
        Assert.Equal(77m, row.GetProperty("unitCost").GetDecimal());
        Assert.Equal(23m, row.GetProperty("margin").GetDecimal());
    }

    [Fact]
    public async Task S23_10_a_line_that_is_cheap_with_no_price_change_in_the_window_is_a_price_problem_with_no_drivers()
    {
        using var owner = await OwnerAsync();
        var (product, _) = await CostedProductAsync(owner, "Cheap Door", 60m, 50m);
        var no = await MarginApi.OrderAsync(owner, product, 60m);

        var row = MarginApi.RowOf(await MarginApi.ListAsync(owner), no);

        Assert.Equal("price", row.GetProperty("reason").GetString());
        Assert.Empty(row.GetProperty("drivers").EnumerateArray());
        Assert.Equal(row.GetProperty("margin").GetDecimal(), row.GetProperty("marginBefore").GetDecimal());
    }

    [Fact]
    public async Task A_price_change_older_than_the_window_does_not_make_a_driver()
    {
        using var owner = await OwnerAsync();
        var (product, item) = await CostedProductAsync(owner, "Old Change Door", 60m, 50m);
        await MarginApi.ChangeCostAsync(owner, item, "Old Change Door مادة", 2.500m);
        await factory.ExecuteAsync("UPDATE inventory.cost_changes SET changed_at = now() - interval '40 days'");
        var no = await MarginApi.OrderAsync(owner, product, 60m);

        var row = MarginApi.RowOf(await MarginApi.ListAsync(owner), no);

        Assert.Equal("price", row.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task S23_13_raising_the_limit_to_35_percent_drops_the_cached_list_and_lists_more_lines()
    {
        using var owner = await OwnerAsync();
        var (product, _) = await CostedProductAsync(owner, "Limit Door", 100m, 70m);
        var no = await MarginApi.OrderAsync(owner, product, 100m);
        Assert.False(MarginApi.Has(await MarginApi.ListAsync(owner), no));
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/margin", etag, new { minMarginPercent = 35m, lookbackDays = 30, costFromReceipt = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await MarginApi.ListAsync(owner);
        Assert.True(MarginApi.Has(list, no));
        Assert.Equal(35m, MarginApi.RowOf(list, no).GetProperty("minMargin").GetDecimal());
    }

    [Fact]
    public async Task S23_14_a_limit_of_95_is_400_with_the_failed_rule_and_without_if_match_is_428_and_the_settings_show_the_margin_section()
    {
        using var owner = await OwnerAsync();
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var tooHigh = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/margin", etag, new { minMarginPercent = 95m, lookbackDays = 30, costFromReceipt = true });
        var both = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/margin", etag, new { minMarginPercent = 95m, lookbackDays = 0, costFromReceipt = true });
        var noMatch = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/margin", null, new { minMarginPercent = 30m, lookbackDays = 30, costFromReceipt = true });
        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/margin", etag, new { minMarginPercent = 30m, lookbackDays = 45, costFromReceipt = false });

        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        Assert.Equal(["min"], (await IdentityApi.JsonAsync(tooHigh)).GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(["min", "lookback"], (await IdentityApi.JsonAsync(both)).GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var margin = (await IdentityApi.JsonAsync(ok)).GetProperty("margin");
        Assert.Equal(30m, margin.GetProperty("minMarginPercent").GetDecimal());
        Assert.Equal(45, margin.GetProperty("lookbackDays").GetInt32());
        Assert.False(margin.GetProperty("costFromReceipt").GetBoolean());
        var read = (await owner.GetFromJsonAsync<JsonElement>("/api/v1/settings")).GetProperty("margin");
        Assert.Equal(45, read.GetProperty("lookbackDays").GetInt32());
    }

    [Fact]
    public async Task Changing_the_margin_settings_needs_accounting_edit()
    {
        var viewer = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "accounting.view");
        using var client = factory.ClientFor(viewer);

        var response = await IdentityApi.SendAsync(client, HttpMethod.Put, "/api/v1/settings/margin", "\"1\"", new { minMarginPercent = 30m, lookbackDays = 30, costFromReceipt = true });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task S23_15_the_list_the_summary_and_the_export_need_accounting_view()
    {
        var nobody = Guid.CreateVersion7();
        using var denied = factory.ClientFor(nobody);
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync(MarginApi.Watch)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync($"{MarginApi.Watch}/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync($"{MarginApi.Watch}/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(MarginApi.Watch)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{MarginApi.Watch}/summary")).StatusCode);
    }

    [Fact]
    public async Task S23_16_sort_by_impact_orders_by_the_loss_in_dinars_and_an_unknown_sort_kind_or_margin_is_400()
    {
        using var owner = await OwnerAsync();
        var (product, _) = await CostedProductAsync(owner, "Sort Door", 60m, 50m);
        var small = await MarginApi.OrderAsync(owner, product, 60m);
        var middle = await MarginApi.OrderAsync(owner, product, 55m);
        var big = await MarginApi.OrderAsync(owner, product, 64m, qty: 20);

        var byImpact = await MarginApi.ListAsync(owner, "sort=impact");
        var byMargin = await MarginApi.ListAsync(owner);
        var onlyQuotes = await MarginApi.ListAsync(owner, "kind=quote");
        var tight = await MarginApi.ListAsync(owner, "maxMargin=15");

        Assert.Equal([big, middle, small], byImpact.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("docNo").GetString()));
        Assert.Equal([middle, small, big], byMargin.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("docNo").GetString()));
        Assert.Equal(40m, MarginApi.RowOf(byImpact, big).GetProperty("lossKwd").GetDecimal());
        Assert.Equal(0, onlyQuotes.GetProperty("total").GetInt32());
        Assert.Equal([middle], tight.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("docNo").GetString()));
        foreach (var bad in new[] { "sort=foo", "kind=invoice", "maxMargin=95", "maxMargin=-1" })
        {
            var response = await owner.GetAsync($"{MarginApi.Watch}?{bad}");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await IdentityApi.JsonAsync(response)).TryGetProperty("errors", out _), bad);
        }
    }

    [Fact]
    public async Task The_list_pages_and_the_summary_counts_the_lines_the_worst_one_and_the_last_cost_change()
    {
        using var owner = await OwnerAsync();
        var (product, item) = await CostedProductAsync(owner, "Summary Door", 60m, 50m);
        var quote = await MarginApi.QuoteAsync(factory, product);
        var worst = await MarginApi.OrderAsync(owner, product, 55m);
        var other = await MarginApi.OrderAsync(owner, product, 60m);
        await MarginApi.ChangeCostAsync(owner, item, "Summary Door مادة", 2.000m + 0.001m);

        var page = await MarginApi.ListAsync(owner, "pageSize=2&page=2");
        var summary = await MarginApi.SummaryAsync(owner);

        Assert.Equal(3, page.GetProperty("total").GetInt32());
        Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(3, summary.GetProperty("below").GetInt32());
        Assert.Equal(1, summary.GetProperty("quotes").GetInt32());
        Assert.Equal(2, summary.GetProperty("orders").GetInt32());
        Assert.Equal(25m, summary.GetProperty("minMargin").GetDecimal());
        Assert.Equal(worst, summary.GetProperty("worst").GetProperty("docNo").GetString());
        Assert.True(summary.GetProperty("lossKwd").GetDecimal() > 0);
        Assert.NotEqual(JsonValueKind.Null, summary.GetProperty("lastCostChangeAt").ValueKind);
        Assert.NotNull(quote);
        Assert.NotNull(other);
    }

    [Fact]
    public async Task S23_18_the_xlsx_export_is_a_designed_rtl_sheet_with_the_margin_as_a_percent_number_and_a_subtotal_of_the_loss()
    {
        using var owner = await OwnerAsync();
        var (product, _) = await CostedProductAsync(owner, "Export Door", 60m, 50m);
        await MarginApi.OrderAsync(owner, product, 60m, qty: 2);
        await MarginApi.OrderAsync(owner, product, 55m);

        var response = await owner.GetAsync($"{MarginApi.Watch}/export?format=xlsx");
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'), StringComparison.Ordinal);
        using var workbook = DocumentsApi.OpenWorkbook(bytes);
        var sheet = workbook.Worksheet(1);
        Assert.True(sheet.RightToLeft);
        Assert.Equal(3, sheet.SheetView.SplitRow);
        Assert.True(sheet.Cell(1, 1).IsMerged());
        var headers = sheet.Row(3).CellsUsed().Select(c => c.GetString()).ToList();
        var margin = headers.IndexOf("الهامش") + 1;
        var loss = headers.IndexOf("الخسارة") + 1;
        Assert.True(margin > 0 && loss > 0);
        Assert.Equal("0.00%", sheet.Cell(4, margin).Style.NumberFormat.Format);
        Assert.Equal(ClosedXML.Excel.XLDataType.Number, sheet.Cell(4, margin).DataType);
        Assert.Equal(0.0909, (double)sheet.Cell(4, margin).GetDouble(), 3);
        var lastData = sheet.LastRowUsed()!.RowNumber() - 1;
        Assert.Equal(2, lastData - 3);
        Assert.Contains("SUBTOTAL", sheet.Cell(lastData + 1, loss).FormulaA1, StringComparison.Ordinal);

        var csv = await owner.GetAsync($"{MarginApi.Watch}/export?format=csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{MarginApi.Watch}/export?format=pdf")).StatusCode);
    }

    [Fact]
    public async Task S23_19_the_number_of_queries_does_not_grow_with_the_number_of_lines()
    {
        using var owner = await OwnerAsync();
        var (product, _) = await CostedProductAsync(owner, "Query Door", 60m, 50m);
        await MarginApi.OrderAsync(owner, product, 60m);
        var before = factory.Sql.Count;
        await MarginApi.ListAsync(owner, "pageSize=10");
        var one = factory.Sql.Count - before;

        for (var i = 0; i < 6; i++)
        {
            await MarginApi.OrderAsync(owner, product, 60m);
            await MarginApi.QuoteAsync(factory, product);
        }

        before = factory.Sql.Count;
        var list = await MarginApi.ListAsync(owner, "pageSize=11");
        var many = factory.Sql.Count - before;

        Assert.Equal(13, list.GetProperty("total").GetInt32());
        Assert.Equal(one, many);
    }
}
