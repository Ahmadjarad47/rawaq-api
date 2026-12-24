using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Catalog;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>HTTP helpers so the part 05 scenarios read like the spec.</summary>
public static class SalesApi
{
    public const string PublicQuotes = "/api/v1/public/quotes";

    /// <summary>The id of a catalog product by its slug (the admin list, any signed-in user).</summary>
    public static async Task<Guid> ProductIdAsync(HttpClient signedIn, string slug) => CatalogApi.IdOf(await CatalogApi.ProductAsync(signedIn, slug));

    /// <summary>One line of a request. <paramref name="accessoryIds"/> null leaves the property out (the defaults).</summary>
    public static Dictionary<string, object?> Line(Guid productId, string color = "white", int width = 90, int height = 210, int qty = 1, string[]? accessoryIds = null)
    {
        var line = new Dictionary<string, object?> { ["productId"] = productId, ["color"] = color, ["width"] = width, ["height"] = height, ["qty"] = qty };
        if (accessoryIds is not null)
        {
            line["accessoryIds"] = accessoryIds;
        }

        return line;
    }

    public static Dictionary<string, object?> Designer(
        object[] lines, string name = "زبون المصمم", string phone = "+965 9955 1234", string? eta = null, string? website = null, decimal? clientTotal = null) => new()
    {
        ["customerName"] = name,
        ["phone"] = phone,
        ["email"] = "visitor@example.com",
        ["city"] = "حولي",
        ["notes"] = null,
        ["source"] = "configurator",
        ["eta"] = eta,
        ["lines"] = lines,
        ["clientTotal"] = clientTotal,
        ["website"] = website,
    };

    public static Dictionary<string, object?> Contact(string? notes = "أريد عرض سعر لعمارة", string phone = "+965 9955 1234", string? website = null) => new()
    {
        ["customerName"] = "زبون التواصل",
        ["phone"] = phone,
        ["email"] = "visitor@example.com",
        ["source"] = "contact",
        ["notes"] = notes,
        ["website"] = website,
    };

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, object body) => client.PostAsJsonAsync(PublicQuotes, body);

    public static async Task<JsonElement> QuotesAsync(HttpClient client, string query = "pageSize=200")
    {
        var response = await client.GetAsync($"/api/v1/quotes?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> QuoteByNoAsync(HttpClient client, string no) =>
        (await QuotesAsync(client)).GetProperty("items").EnumerateArray().Single(q => q.GetProperty("no").GetString() == no);

    /// <summary>A bare order row (no lines, customer c1) that a converted quote row can point at, now that the foreign key exists.</summary>
    public static Task InsertBareOrderAsync(ApiFactory factory, Guid id) => factory.ExecuteAsync($"""
        INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at)
        VALUES ('{id}', 'ORD-T-{id.ToString("N")[..8]}', '{Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1)}', 'موقع', 'pending', 0, current_date, current_date, 0, 0, 0, now(), now());
        """);

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    public static string[] Codes(JsonElement line) => [.. line.GetProperty("accessories").EnumerateArray().Select(a => a.GetProperty("id").GetString()!)];
}
