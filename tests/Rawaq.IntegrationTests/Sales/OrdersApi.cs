using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>HTTP helpers so the part 06 scenarios read like the spec.</summary>
public static class OrdersApi
{
    public const string Orders = "/api/v1/orders";

    public static string Today() => IdentityApi.KuwaitToday();

    public static string DaysFromToday(int days) =>
        DateOnly.ParseExact(Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>One line of an order request. <paramref name="id"/> is for an existing line of an edit.</summary>
    public static Dictionary<string, object?> Item(Guid productId, int qty = 2, decimal unitPrice = 50m, string? color = "white", int? width = 90, int? height = 210, Guid? id = null) =>
        new() { ["id"] = id, ["productId"] = productId, ["qty"] = qty, ["unitPrice"] = unitPrice, ["color"] = color, ["width"] = width, ["height"] = height };

    public static Dictionary<string, object?> Draft(Guid customerId, object[] items, string site = "فيلا القرين", string? dueDate = null, string? notes = null) => new()
    {
        ["customerId"] = customerId,
        ["site"] = site,
        ["dueDate"] = dueDate ?? DaysFromToday(14),
        ["notes"] = notes,
        ["items"] = items,
    };

    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, object body) => client.PostAsJsonAsync(Orders, body);

    /// <summary>Creates an order and returns it (the 201 body).</summary>
    public static async Task<JsonElement> CreateOkAsync(HttpClient client, object body)
    {
        var response = await CreateAsync(client, body);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>An order of one line, <paramref name="total"/> in all (qty 1), for the customer (c1 by default).</summary>
    public static async Task<JsonElement> CreateSimpleAsync(HttpClient client, ProductRefs products, decimal total = 100m, int customer = 1, string? color = "white") =>
        await CreateOkAsync(client, Draft(CrmSeedCatalog.CustomerId(customer), [Item(products.Plain, 1, total, color)]));

    public static async Task<JsonElement> ListAsync(HttpClient client, string query = "pageSize=200")
    {
        var response = await client.GetAsync($"{Orders}?{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> GetAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Orders}/{id}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> ByNoAsync(HttpClient client, string no) =>
        (await ListAsync(client)).GetProperty("items").EnumerateArray().Single(o => o.GetProperty("no").GetString() == no);

    public static Guid IdOf(JsonElement order) => order.GetProperty("id").GetGuid();

    public static string Etag(JsonElement order) => $"\"{order.GetProperty("version").GetUInt32()}\"";

    /// <summary>The ETag a response carries (the one to use for the next write).</summary>
    public static string EtagOf(HttpResponseMessage response) => response.Headers.ETag!.ToString();

    public static Task<HttpResponseMessage> StageAsync(HttpClient client, Guid id, string? etag, int? stage) =>
        IdentityApi.SendAsync(client, HttpMethod.Patch, $"{Orders}/{id}/stage", etag, new { stage });

    public static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid id, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Orders}/{id}/cancel", etag);

    public static Task<HttpResponseMessage> ReopenAsync(HttpClient client, Guid id, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Orders}/{id}/reopen", etag);

    public static Task<HttpResponseMessage> PayAsync(HttpClient client, Guid id, string? etag, object amount, string? paidOn = null, string method = "cash", string? note = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Orders}/{id}/payments", etag, new { amount, paidOn = paidOn ?? Today(), method, note });

    public static Task<HttpResponseMessage> DeletePaymentAsync(HttpClient client, Guid id, Guid paymentId, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Delete, $"{Orders}/{id}/payments/{paymentId}", etag);

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, Guid id, string? etag, object body) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"{Orders}/{id}", etag, body);

    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, Guid id, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Delete, $"{Orders}/{id}", etag);

    /// <summary>The write body of an existing order (what a PUT sends back), with the changes applied.</summary>
    public static Dictionary<string, object?> BodyOf(JsonElement order, Func<List<Dictionary<string, object?>>, List<Dictionary<string, object?>>>? items = null, string? site = null, Guid? customerId = null)
    {
        var lines = order.GetProperty("items").EnumerateArray().Select(i => Item(
            i.GetProperty("productId").GetGuid(),
            i.GetProperty("qty").GetInt32(),
            i.GetProperty("unitPrice").GetDecimal(),
            i.GetProperty("color").ValueKind == JsonValueKind.Null ? null : i.GetProperty("color").GetString(),
            i.GetProperty("width").ValueKind == JsonValueKind.Null ? null : i.GetProperty("width").GetInt32(),
            i.GetProperty("height").ValueKind == JsonValueKind.Null ? null : i.GetProperty("height").GetInt32(),
            i.GetProperty("id").GetGuid())).ToList();
        return Draft(
            customerId ?? order.GetProperty("customerId").GetGuid(),
            [.. (items?.Invoke(lines) ?? lines)],
            site ?? order.GetProperty("site").GetString()!,
            order.GetProperty("dueDate").GetString(),
            order.GetProperty("notes").ValueKind == JsonValueKind.Null ? null : order.GetProperty("notes").GetString());
    }

    /// <summary>The ids of the products the order scenarios use (plain PVC: white, light grey, beige; modern WPC; the glass door).</summary>
    public static async Task<ProductRefs> ProductsAsync(HttpClient client) => new(
        await SalesApi.ProductIdAsync(client, "pvc-plain-door"),
        await SalesApi.ProductIdAsync(client, "wpc-modern-door"),
        await SalesApi.ProductIdAsync(client, "wpc-glass-door"));

    /// <summary>A second API instance whose clock stands at <paramref name="utc"/> (same database, same cache), for the scenarios about "today".</summary>
    public static WebApplicationFactory<Program> HostAt(ApiFactory factory, DateTimeOffset utc) =>
        factory.CreateHost(configure: builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(utc));
        }));

    /// <summary>A client of another host with the same access token as <paramref name="signedIn"/> (the session is cached, the token is checked against the real clock).</summary>
    public static HttpClient SameUserOn(ApiFactory factory, HttpClient signedIn, WebApplicationFactory<Program> host) =>
        IdentityApi.WithToken(factory, signedIn.DefaultRequestHeaders.Authorization!.Parameter!, host);
}

/// <summary>The products the scenarios order.</summary>
public sealed record ProductRefs(Guid Plain, Guid Modern, Guid Glass);
