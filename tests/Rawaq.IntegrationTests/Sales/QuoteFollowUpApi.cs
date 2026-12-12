using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>HTTP helpers so the part 22 scenarios read like the spec.</summary>
public static class QuoteFollowUpApi
{
    public static string Day(int offset) => OrdersApi.DaysFromToday(offset);

    public static string Url(Guid id, string? path = null) => $"/api/v1/quotes/{id}" + (path is null ? string.Empty : "/" + path);

    /// <summary>The detail (uncached) of a quote by its number.</summary>
    public static async Task<JsonElement> DetailAsync(HttpClient client, string no) => await DetailAsync(client, SalesApi.IdOf(await SalesApi.QuoteByNoAsync(client, no)));

    public static async Task<JsonElement> DetailAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync(Url(id));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>A write with the current ETag of the quote (read just before).</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, Guid id, string path, object? body = null) =>
        await IdentityApi.SendAsync(client, method, Url(id, path), await IdentityApi.EtagAsync(client, Url(id)), body);

    public static Task<HttpResponseMessage> ContactLogAsync(HttpClient client, Guid id, string? note = null, string? nextFollowUp = null) =>
        SendAsync(client, HttpMethod.Post, id, "contact-log", new { note, nextFollowUp });

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, Guid id, string status, string? lostReason = null, string? lostNote = null) =>
        SendAsync(client, HttpMethod.Patch, id, "status", new { status, lostReason, lostNote });

    public static Task<HttpResponseMessage> RemindAsync(HttpClient client, Guid id, string? lang = null) =>
        SendAsync(client, HttpMethod.Post, id, "remind", new { lang });

    /// <summary>A follow-up change: the JSON carries exactly the fields given (an absent one must stay as it is).</summary>
    public static Task<HttpResponseMessage> FollowUpAsync(HttpClient client, Guid id, Dictionary<string, object?> body) => SendAsync(client, HttpMethod.Patch, id, "follow-up", body);

    public static Task<HttpResponseMessage> ConvertAsync(HttpClient client, Guid id) => SendAsync(client, HttpMethod.Post, id, "convert");

    public static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static string[] FailedRules(JsonElement problem) => [.. problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!)];
}

/// <summary>Cache helpers for tests that change a table behind the API's back.</summary>
public static class QuoteFollowUpCache
{
    public static Task InvalidateAsync(this IServiceProvider services, params string[] tags) =>
        services.GetRequiredService<ICacheService>().RemoveByTagAsync(tags);
}
