using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Projects;

/// <summary>HTTP helpers so the part 20 scenarios read like the spec.</summary>
public static class ProjectsApi
{
    public const string Projects = "/api/v1/contract-projects";

    /// <summary>The seed contractor c1 (شركة الخليج للمقاولات) and c2, the customers the scenarios use.</summary>
    public static Guid Customer(int number = 1) => Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(number);

    public static async Task ResetAsync(ApiFactory factory)
    {
        await factory.ResetOrdersAsync();
        await factory.ExecuteAsync("DELETE FROM sales.contract_projects; DELETE FROM sales.contractor_prices; DELETE FROM sales.contractor_terms; DELETE FROM numbering.counters WHERE scope = 'project';");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["projects", "orders", "customers", "contractor-pricing:" + Customer(1), "contractor-pricing:" + Customer(2)]);
    }

    public static Dictionary<string, object?> Body(Guid customerId, string name = "برج السالمية", object? retentionPercent = null, string site = "السالمية، قطعة 4") =>
        new() { ["customerId"] = customerId, ["name"] = name, ["site"] = site, ["retentionPercent"] = retentionPercent };

    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, object body) => client.PostAsJsonAsync(Projects, body);

    public static async Task<JsonElement> CreateOkAsync(HttpClient client, object body)
    {
        var response = await CreateAsync(client, body);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> GetAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Projects}/{id}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Guid IdOf(JsonElement e) => e.GetProperty("id").GetGuid();

    public static string Etag(JsonElement e) => $"\"{e.GetProperty("version").GetUInt32()}\"";

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid id, string action, string? etag, object? body = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Projects}/{id}/{action}", etag, body ?? new { });

    /// <summary>An order of one line for the customer inside a project (the phase is optional), returns the created order.</summary>
    public static async Task<JsonElement> OrderAsync(HttpClient client, ProductRefs products, Guid customerId, Guid? projectId, decimal total, string? phase = null)
    {
        var body = OrdersApi.Draft(customerId, [OrdersApi.Item(products.Plain, 1, total)]);
        body["projectId"] = projectId;
        body["phase"] = phase;
        return await OrdersApi.CreateOkAsync(client, body);
    }

    /// <summary>Issues the invoice of an order and returns the order as the API now shows it.</summary>
    public static async Task<JsonElement> InvoiceAsync(HttpClient client, JsonElement order)
    {
        var issued = await DocumentsApi.IssueAsync(client, OrdersApi.IdOf(order), OrdersApi.Etag(order));
        Assert.True(issued.IsSuccessStatusCode);
        return await OrdersApi.GetAsync(client, OrdersApi.IdOf(order));
    }

    /// <summary>A new contractor customer with no orders, so a statement starts from nothing.</summary>
    public static async Task<Guid> NewCustomerAsync(HttpClient client, string name = "مقاول الكشف")
    {
        var response = await client.PostAsJsonAsync("/api/v1/customers", new { name, type = "contractor", phone = "+965 5555 " + Random.Shared.Next(1000, 9999), city = "حولي" });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    public static string Ago(int days) => OrdersApi.DaysFromToday(-days);
}
