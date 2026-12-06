using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>HTTP helpers so the part 02 scenarios read like the spec.</summary>
public static class MasterDataApi
{
    public const string Bundle = "/api/v1/public/master-data";

    public static async Task<JsonElement> BundleAsync(HttpClient client)
    {
        var response = await client.GetAsync(Bundle);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>The lookups of one kind from the public bundle (every item, active or not).</summary>
    public static JsonElement.ArrayEnumerator InBundle(JsonElement bundle, string kind) =>
        bundle.GetProperty("lookups").GetProperty(kind).EnumerateArray();

    public static JsonElement BundleItem(JsonElement bundle, string kind, string code) =>
        InBundle(bundle, kind).Single(i => i.GetProperty("code").GetString() == code);

    public static async Task<JsonElement> LookupAsync(HttpClient client, string kind, string code)
    {
        var list = await client.GetFromJsonAsync<JsonElement>($"/api/v1/lookups?kind={kind}");
        return list.EnumerateArray().Single(i => i.GetProperty("code").GetString() == code);
    }

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    /// <summary>The write body of an existing item (everything but id and version), with the given fields replaced.</summary>
    public static Dictionary<string, object?> BodyOf(JsonElement item, params (string Name, object? Value)[] changes)
    {
        var body = item.EnumerateObject()
            .Where(p => p.Name is not ("id" or "version"))
            .ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
        foreach (var (name, value) in changes)
        {
            body[name] = value;
        }

        return body;
    }

    public static Task<HttpResponseMessage> UpdateLookupAsync(HttpClient client, JsonElement item, params (string Name, object? Value)[] changes) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"/api/v1/lookups/{item.GetProperty("id").GetGuid()}", Etag(item), BodyOf(item, changes));

    public static Task<HttpResponseMessage> DeleteLookupAsync(HttpClient client, JsonElement item) =>
        IdentityApi.SendAsync(client, HttpMethod.Delete, $"/api/v1/lookups/{item.GetProperty("id").GetGuid()}", Etag(item));

    public static Task<HttpResponseMessage> CreateLookupAsync(HttpClient client, string kind, string nameAr, object? extra = null, string? nameEn = null, string? code = null)
    {
        var body = new Dictionary<string, object?> { ["kind"] = kind, ["code"] = code, ["nameAr"] = nameAr, ["nameEn"] = nameEn, ["active"] = true, ["order"] = 99 };
        foreach (var property in extra?.GetType().GetProperties() ?? [])
        {
            body[property.Name] = property.GetValue(extra);
        }

        return client.PostAsJsonAsync("/api/v1/lookups", body);
    }

    public static async Task<JsonElement> SettingsAsync(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/v1/settings");

    public static async Task<string> SettingsEtagAsync(HttpClient client) => await IdentityApi.EtagAsync(client, "/api/v1/settings");

    public static object SiteProjectBody(string sector = "villas", string family = "plain", string color = "white", bool active = true, string nameEn = "New Tower") => new
    {
        sector,
        nameAr = "برج جديد",
        nameEn,
        cityAr = "الجهراء",
        cityEn = "Jahra",
        doors = 12,
        year = 2026,
        family,
        color,
        active,
        order = 50,
    };
}
