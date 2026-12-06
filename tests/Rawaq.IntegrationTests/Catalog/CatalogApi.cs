using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>HTTP helpers so the part 03 scenarios read like the spec.</summary>
public static class CatalogApi
{
    public const string PublicProducts = "/api/v1/public/products";

    public static async Task<JsonElement> ProductsAsync(HttpClient client, string query = "pageSize=200")
    {
        var response = await client.GetAsync($"/api/v1/products?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>A product row of the admin list by its slug (carries id, version, colours, hasBom...).</summary>
    public static async Task<JsonElement> ProductAsync(HttpClient client, string slug) =>
        (await ProductsAsync(client)).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("slug").GetString() == slug);

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    /// <summary>The write body of an existing product row, with the given fields replaced.</summary>
    public static Dictionary<string, object?> BodyOf(JsonElement product, params (string Name, object? Value)[] changes)
    {
        var body = new Dictionary<string, object?>();
        foreach (var name in new[] { "type", "family", "name", "nameEn", "width", "height", "price", "colors", "active", "description", "slug" })
        {
            body[name] = product.GetProperty(name).Clone();
        }

        foreach (var (name, value) in changes)
        {
            body[name] = value;
        }

        return body;
    }

    public static Task<HttpResponseMessage> UpdateProductAsync(HttpClient client, JsonElement product, params (string Name, object? Value)[] changes) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"/api/v1/products/{IdOf(product)}", Etag(product), BodyOf(product, changes));

    public static object NewProduct(
        string nameEn = "Test Door", string type = "PVC", string family = "plain", string[]? colors = null, string? slug = null,
        int width = 90, int height = 210, decimal price = 50m, bool active = true) => new
    {
        type,
        family,
        name = "باب تجريبي",
        nameEn,
        width,
        height,
        price,
        colors = colors ?? ["white"],
        active,
        description = (string?)null,
        slug,
    };

    public static async Task<JsonElement> CreateProductAsync(HttpClient client, string nameEn = "Test Door", string[]? colors = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/products", NewProduct(nameEn, colors: colors));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> BomsAsync(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/v1/boms");

    public static async Task<JsonElement> CostProfilesAsync(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/v1/cost-profiles");

    public static object Bom(decimal[]? minutes = null, params (Guid Item, decimal Qty, decimal Waste)[] lines) => new
    {
        lines = lines.Select(l => new { itemId = l.Item, qtyPerDoor = l.Qty, wastePct = l.Waste }).ToArray(),
        processMinutes = new
        {
            cutting = (minutes ?? [18, 30, 10, 6])[0],
            assembly = (minutes ?? [18, 30, 10, 6])[1],
            finishing = (minutes ?? [18, 30, 10, 6])[2],
            packing = (minutes ?? [18, 30, 10, 6])[3],
        },
    };

    public static Task<HttpResponseMessage> PutBomAsync(HttpClient client, Guid productId, object body, string? etag = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"/api/v1/boms/{productId}", etag, body);

    public static async Task<string> BomEtagAsync(HttpClient client, Guid productId) => await IdentityApi.EtagAsync(client, $"/api/v1/boms/{productId}");

    public static Task<HttpResponseMessage> PutCostAsync(HttpClient client, Guid productId, decimal material, decimal labor, decimal overhead, string? etag = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"/api/v1/cost-profiles/{productId}", etag, new { materialCost = material, laborCost = labor, overheadPct = overhead });
}
