using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>HTTP and database helpers so the part 21 scenarios read like the spec.</summary>
public static class SurveysApi
{
    public const string Surveys = "/api/v1/surveys";

    public static string Year() => OrdersApi.Today()[..4];

    public static string No(int n) => $"SRV-{Year()}-{n:D5}";

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    /// <summary>
    /// Starts a survey scenario from nothing: the orders reset (which also removes the quotes and, through the foreign keys, the surveys), the survey counter gone, and the two development quotes and the
    /// development operations data back. The development surveys are not seeded (see SurveySeedTests).
    /// </summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await factory.ResetOrdersAsync();
        await factory.ExecuteAsync("DELETE FROM operations.surveys; DELETE FROM numbering.counters WHERE scope = 'survey';");
    }

    /// <summary>One opening of a request; <paramref name="accessoryCodes"/> null leaves the property out (the default accessories).</summary>
    public static Dictionary<string, object?> Opening(
        string label = "غرفة 1", int width = 90, int height = 210, string direction = "left-in", Guid? productId = null, string? color = null, int qty = 1,
        int? wallDepth = 20, string? notes = null, Guid? clientId = null, string[]? accessoryCodes = null)
    {
        var opening = new Dictionary<string, object?>
        {
            ["clientId"] = clientId ?? Guid.NewGuid(),
            ["label"] = label,
            ["width"] = width,
            ["height"] = height,
            ["wallDepth"] = wallDepth,
            ["direction"] = direction,
            ["productId"] = productId,
            ["color"] = color,
            ["qty"] = qty,
            ["notes"] = notes,
        };
        if (accessoryCodes is not null)
        {
            opening["accessoryCodes"] = accessoryCodes;
        }

        return opening;
    }

    public static Dictionary<string, object?> Body(
        object[]? openings = null, Guid? clientId = null, Guid? customerId = null, Guid? quoteId = null, string? name = "أحمد العنزي", string? phone = "+965 9955 1234",
        string? address = "قطعة 3، شارع 7، منزل 12", string? city = "حولي", string? visitDate = null, Guid? teamId = null, string? surveyor = "خالد الرشيدي", string? notes = null) => new()
    {
        ["clientId"] = clientId,
        ["customerId"] = customerId,
        ["quoteId"] = quoteId,
        ["contactName"] = name,
        ["phone"] = phone,
        ["address"] = address,
        ["city"] = city,
        ["visitDate"] = visitDate ?? OrdersApi.DaysFromToday(1),
        ["teamId"] = teamId,
        ["surveyor"] = surveyor,
        ["notes"] = notes,
        ["openings"] = openings ?? [Opening()],
    };

    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, object body) => client.PostAsJsonAsync(Surveys, body);

    public static async Task<JsonElement> CreateOkAsync(HttpClient client, object body)
    {
        var response = await CreateAsync(client, body);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, JsonElement survey, object body) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"{Surveys}/{IdOf(survey)}", Etag(survey), body);

    public static Task<HttpResponseMessage> ActionAsync(HttpClient client, Guid id, string etag, string action) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Surveys}/{id}/{action}", etag);

    public static Task<HttpResponseMessage> ActionAsync(HttpClient client, JsonElement survey, string action) => ActionAsync(client, IdOf(survey), Etag(survey), action);

    /// <summary>Runs an action that must succeed and returns the survey it answers (for <c>convert</c> the survey part is returned by <see cref="ConvertAsync"/>).</summary>
    public static async Task<JsonElement> ActionOkAsync(HttpClient client, JsonElement survey, string action)
    {
        var response = await ActionAsync(client, survey, action);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<JsonElement> SubmitAsync(HttpClient client, JsonElement survey) => ActionOkAsync(client, survey, "submit");

    public static async Task<JsonElement> GetAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Surveys}/{id}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> ListAsync(HttpClient client, string query = "pageSize=200")
    {
        var response = await client.GetAsync($"{Surveys}?{query}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<(HttpResponseMessage Response, JsonElement Body)> ConvertAsync(HttpClient client, JsonElement survey)
    {
        var response = await ActionAsync(client, survey, "convert");
        return (response, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    public static async Task<string> CodeOf(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    public static Task<HttpResponseMessage> PdfAsync(HttpClient client, Guid id, string? lang = null) =>
        client.GetAsync($"{Surveys}/{id}/sheet.pdf" + (lang is null ? string.Empty : $"?lang={lang}"));

    /// <summary>The product ids the scenarios use: the plain WPC door (colours oak, white...), the modern one and the glass one.</summary>
    public static async Task<(Guid Plain, Guid Modern, Guid Glass)> ProductsAsync(HttpClient client) => (
        await SalesApi.ProductIdAsync(client, "wpc-plain-door"),
        await SalesApi.ProductIdAsync(client, "wpc-modern-door"),
        await SalesApi.ProductIdAsync(client, "wpc-glass-door"));

    /// <summary>A client of a bare user with exactly the permissions given.</summary>
    public static HttpClient ClientWith(ApiFactory factory, params string[] permissions)
    {
        var id = Guid.CreateVersion7();
        foreach (var permission in permissions)
        {
            factory.Permissions.Grant(id, permission);
        }

        return factory.ClientFor(id);
    }

    /// <summary>A survey of <paramref name="openings"/> submitted and ready to convert.</summary>
    public static async Task<JsonElement> SubmittedAsync(HttpClient client, params object[] openings) =>
        await SubmitAsync(client, await CreateOkAsync(client, Body(openings)));
}
