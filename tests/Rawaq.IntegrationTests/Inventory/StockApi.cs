using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>HTTP helpers so the part 07 scenarios read like the spec.</summary>
public static class StockApi
{
    public const string Stock = "/api/v1/stock";
    public const string Moves = "/api/v1/stock-moves";
    public const string Vouchers = "/api/v1/vouchers";
    public const string PurchaseOrders = "/api/v1/purchase-orders";

    public static string Today() => IdentityApi.KuwaitToday();

    public static string DaysFromToday(int days) =>
        DateOnly.ParseExact(Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static Dictionary<string, object?> ItemBody(
        string name = "صنف تجريبي", decimal cost = 1.5m, decimal min = 10m, string category = "profile", string unit = "متر", string? supplier = null, string? materialKey = null, bool active = true, decimal? opening = null) =>
        new() { ["name"] = name, ["category"] = category, ["unit"] = unit, ["minQty"] = min, ["cost"] = cost, ["supplier"] = supplier, ["materialKey"] = materialKey, ["active"] = active, ["openingQty"] = opening };

    public static Task<HttpResponseMessage> CreateItemAsync(HttpClient client, object body) => client.PostAsJsonAsync(Stock, body);

    /// <summary>Creates an item (asserting 201) and returns its id.</summary>
    public static async Task<Guid> AddItemAsync(HttpClient client, string name = "صنف تجريبي", decimal cost = 1.5m, decimal opening = 0m, decimal min = 10m, string? supplier = null, string? materialKey = null, bool active = true)
    {
        var response = await CreateItemAsync(client, ItemBody(name, cost, min, supplier: supplier, materialKey: materialKey, active: active, opening: opening > 0 ? opening : null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> GetItemAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Stock}/{id}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<decimal> QtyAsync(HttpClient client, Guid id) => (await GetItemAsync(client, id)).GetProperty("qty").GetDecimal();

    /// <summary>The id of a seeded item by its number (k1..k14).</summary>
    public static async Task<Guid> SeedItemAsync(ApiFactory factory, int number) =>
        Guid.Parse(await factory.ScalarAsync($"SELECT id FROM inventory.stock_items WHERE name = '{InventorySeedCatalog.Items[number - 1].Name}'"));

    public static string Etag(JsonElement record) => $"\"{record.GetProperty("version").GetUInt32()}\"";

    public static string EtagOf(HttpResponseMessage response) => response.Headers.ETag!.ToString();

    public static Task<HttpResponseMessage> PostMoveAsync(HttpClient client, Guid itemId, string kind, decimal qty, string? date = null, string? reference = null, string? note = null) =>
        client.PostAsJsonAsync(Moves, new { itemId, kind, qty, date = date ?? Today(), @ref = reference, note });

    public static async Task<JsonElement> MovesAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"{Moves}?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static object[] Lines(params (Guid Item, decimal Qty)[] lines) => [.. lines.Select(l => new { itemId = l.Item, qty = l.Qty })];

    public static Dictionary<string, object?> VoucherBody(object[] lines, Guid? orderId = null, string? date = null, string? note = null, bool issueNow = false, string? issuedBy = null) =>
        new() { ["orderId"] = orderId, ["date"] = date ?? Today(), ["note"] = note, ["lines"] = lines, ["issueNow"] = issueNow, ["issuedBy"] = issuedBy };

    public static Task<HttpResponseMessage> CreateVoucherAsync(HttpClient client, object body) => client.PostAsJsonAsync(Vouchers, body);

    public static async Task<JsonElement> CreateVoucherOkAsync(HttpClient client, object body)
    {
        var response = await CreateVoucherAsync(client, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> IssueAsync(HttpClient client, Guid id, string? etag, string? issuedBy = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Vouchers}/{id}/issue", etag, issuedBy is null ? null : new { issuedBy });

    public static Task<HttpResponseMessage> CancelVoucherAsync(HttpClient client, Guid id, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Vouchers}/{id}/cancel", etag);

    public static async Task<JsonElement> GetVoucherAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Vouchers}/{id}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<Guid> SeedVoucherAsync(ApiFactory factory, string no) => Guid.Parse(await factory.ScalarAsync($"SELECT id FROM inventory.vouchers WHERE no = '{no}'"));

    public static object[] PoLines(params (Guid Item, decimal Qty, decimal UnitCost)[] lines) => [.. lines.Select(l => new { itemId = l.Item, qty = l.Qty, unitCost = l.UnitCost })];

    public static Dictionary<string, object?> PoBody(object[] lines, string? supplier = "الخليج للبلاستيك", string? date = null, string? expectedDate = null, string? notes = null) =>
        new() { ["supplier"] = supplier, ["date"] = date ?? Today(), ["expectedDate"] = expectedDate ?? DaysFromToday(7), ["notes"] = notes, ["lines"] = lines };

    public static Task<HttpResponseMessage> CreatePoAsync(HttpClient client, object body) => client.PostAsJsonAsync(PurchaseOrders, body);

    public static async Task<JsonElement> CreatePoOkAsync(HttpClient client, object body)
    {
        var response = await CreatePoAsync(client, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> PoActionAsync(HttpClient client, Guid id, string action, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{PurchaseOrders}/{id}/{action}", etag);

    public static async Task<JsonElement> GetPoAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{PurchaseOrders}/{id}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<Guid> SeedPoAsync(ApiFactory factory, string no) => Guid.Parse(await factory.ScalarAsync($"SELECT id FROM inventory.purchase_orders WHERE no = '{no}'"));

    public static async Task<JsonElement> SuggestionsAsync(HttpClient client, bool includeBom = false)
    {
        var response = await client.GetAsync($"{PurchaseOrders}/suggestions?includeBom={includeBom.ToString().ToLowerInvariant()}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
