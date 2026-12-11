using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Common;
using Rawaq.Infrastructure.Persistence;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Catalog;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.MarginWatch;

/// <summary>HTTP and database helpers so the part 23 scenarios read like the spec. Every test starts with no quotes and no orders, so the watch holds only what the test made.</summary>
internal static class MarginApi
{
    public const string Watch = "/api/v1/insights/margin-watch";

    private static readonly string[] CacheTags = ["quotes", "orders", "stock", "boms", "cost-profiles", "settings", "products", "master-data", "reports"];

    /// <summary>The seed state, then no quotes or orders at all, no price history, no marks, no notifications and the default margin settings.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await DropTestProductsAsync(factory);
        await factory.ResetOrdersAsync();
        await factory.ResetMessagingAsync();
        await factory.ExecuteAsync("""
            TRUNCATE sales.orders CASCADE; TRUNCATE sales.quotes CASCADE; DELETE FROM numbering.counters WHERE scope IN ('order', 'quote');
            TRUNCATE inventory.cost_changes, inventory.margin_alert_marks;
            UPDATE masterdata.settings SET min_margin_percent = 25, margin_lookback_days = 30, cost_from_receipt = true;
            TRUNCATE public.audit_log, outbox.messages;
            """);
        await EvictAsync(factory);
    }

    public static async Task CleanUpAsync(ApiFactory factory)
    {
        await DropTestProductsAsync(factory);
        await factory.ExecuteAsync("""
            TRUNCATE inventory.cost_changes, inventory.margin_alert_marks;
            UPDATE masterdata.settings SET min_margin_percent = 25, margin_lookback_days = 30, cost_from_receipt = true;
            """);
        await factory.ResetOrdersAsync();
        await factory.ResetMessagingAsync();
    }

    /// <summary>The products the tests made (names start with <c>MW </c>) go, with the quotes and orders that point at them, so the seeders find only the seed products.</summary>
    private static async Task DropTestProductsAsync(ApiFactory factory)
    {
        await factory.ExecuteAsync("TRUNCATE sales.orders CASCADE; TRUNCATE sales.quotes CASCADE; DELETE FROM catalog.products WHERE name_en LIKE 'MW %'");
    }

    /// <summary>After a change made with SQL: the cached margin watch and the lists it reads are dropped, as the ChangeMap does for a change made through the API.</summary>
    public static Task EvictAsync(ApiFactory factory) => factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(CacheTags);

    public static async Task<Guid> ItemAsync(HttpClient client, string name, decimal cost) => await StockApi.AddItemAsync(client, name, cost);

    /// <summary>A product that is 90 x 210 and costs 100 unless said otherwise, in the given colours.</summary>
    public static async Task<Guid> ProductAsync(HttpClient client, string nameEn, decimal price = 100m, string[]? colors = null, int width = 90, int height = 210)
    {
        var response = await client.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct($"MW {nameEn} {Guid.NewGuid():N}", colors: colors, price: price, width: width, height: height));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return CatalogApi.IdOf(await IdentityApi.JsonAsync(response));
    }

    public static async Task SetBomAsync(HttpClient client, Guid productId, params (Guid Item, decimal Qty, decimal Waste, string? Color, bool Scales)[] lines)
    {
        var body = new
        {
            lines = lines.Select(l => new { itemId = l.Item, qtyPerDoor = l.Qty, wastePct = l.Waste, color = l.Color, scalesWithArea = l.Scales }).ToArray(),
            processMinutes = new { cutting = 10, assembly = 10, finishing = 10, packing = 10 },
        };
        var response = await CatalogApi.PutBomAsync(client, productId, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>An open quote of one line for the product, at the product's own size (the price of the line is the product's price). Returns the quote number.</summary>
    public static async Task<string> QuoteAsync(ApiFactory factory, Guid productId, string color = "white", int qty = 1, int width = 90, int height = 210)
    {
        using var anonymous = factory.CreateBareClient();
        var response = await SalesApi.PostAsync(anonymous, SalesApi.Designer([SalesApi.Line(productId, color, width, height, qty)]));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await IdentityApi.JsonAsync(response)).GetProperty("no").GetString()!;
    }

    /// <summary>An order of one item in the measure stage for the first seed customer. Returns the order number.</summary>
    public static async Task<string> OrderAsync(HttpClient client, Guid productId, decimal unitPrice, string? color = "white", int qty = 1, int? width = 90, int? height = 210)
    {
        var order = await OrdersApi.CreateOkAsync(client, OrdersApi.Draft(CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(productId, qty, unitPrice, color, width, height)]));
        return order.GetProperty("no").GetString()!;
    }

    public static async Task ChangeCostAsync(HttpClient client, Guid itemId, string name, decimal cost)
    {
        var item = await StockApi.GetItemAsync(client, itemId);
        var response = await IdentityApi.SendAsync(client, HttpMethod.Put, $"{StockApi.Stock}/{itemId}", StockApi.Etag(item), StockApi.ItemBody(name, cost));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<JsonElement> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync(query.Length == 0 ? Watch : $"{Watch}?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await IdentityApi.JsonAsync(response);
    }

    public static async Task<JsonElement> SummaryAsync(HttpClient client)
    {
        var response = await client.GetAsync($"{Watch}/summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await IdentityApi.JsonAsync(response);
    }

    public static JsonElement RowOf(JsonElement list, string docNo) =>
        list.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("docNo").GetString() == docNo);

    public static bool Has(JsonElement list, string docNo) =>
        list.GetProperty("items").EnumerateArray().Any(r => r.GetProperty("docNo").GetString() == docNo);

    /// <summary>What the daily task scan does when the runner calls it: runs it in its own scope and transaction and saves.</summary>
    public static async Task<string> RunDailyAsync(IServiceProvider services, DateOnly? day = null)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var task = scope.ServiceProvider.GetServices<IDailyTask>().Single(t => t.Code == "margin-watch");
        var summary = string.Empty;
        var result = await db.InTransactionAsync(async token =>
        {
            summary = (await task.RunAsync(day ?? DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)), token)).Summary;
            await db.SaveChangesAsync(token);
            return Result.Success();
        });
        Assert.True(result.IsSuccess);
        return summary;
    }
}
