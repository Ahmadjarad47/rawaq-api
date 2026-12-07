using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;

namespace Rawaq.IntegrationTests.Crm;

/// <summary>HTTP helpers so the part 04 scenarios read like the spec.</summary>
public static class CrmApi
{
    public static object NewCustomer(
        string name = "عميل تجريبي", string type = "individual", string phone = "+965 9000 1111", string? email = null, string? city = null,
        string? status = null, string? notes = null) => new { name, type, phone, email, city, status, notes };

    public static async Task<JsonElement> CustomersAsync(HttpClient client, string query = "pageSize=200")
    {
        var response = await client.GetAsync($"/api/v1/customers?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>The list row of the customer with this phone (digits compared as typed).</summary>
    public static async Task<JsonElement> CustomerByNameAsync(HttpClient client, string name) =>
        (await CustomersAsync(client)).GetProperty("items").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    public static async Task<JsonElement> CreateCustomerAsync(HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/customers", body ?? NewCustomer());
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>The write body of an existing customer row with the given fields replaced.</summary>
    public static Dictionary<string, object?> BodyOf(JsonElement customer, params (string Name, object? Value)[] changes)
    {
        var body = new Dictionary<string, object?>();
        foreach (var name in new[] { "name", "type", "phone", "email", "city", "status", "notes" })
        {
            body[name] = customer.TryGetProperty(name, out var value) ? value.Clone() : null;
        }

        foreach (var (name, value) in changes)
        {
            body[name] = value;
        }

        return body;
    }

    public static Task<HttpResponseMessage> UpdateCustomerAsync(HttpClient client, JsonElement customer, params (string Name, object? Value)[] changes) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"/api/v1/customers/{IdOf(customer)}", Etag(customer), BodyOf(customer, changes));

    public static object NewContact(string name = "جهة تجريبية", string phone = "+965 9000 2222", string? role = null, string? company = null, string? notes = null) =>
        new { name, phone, role, company, notes };

    public static async Task<JsonElement> ContactsAsync(HttpClient client, string query = "pageSize=200")
    {
        var response = await client.GetAsync($"/api/v1/contacts?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> ActivitiesAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"/api/v1/activities?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;
}
