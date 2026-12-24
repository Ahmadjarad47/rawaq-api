using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>HTTP and database helpers so the part 27 scenarios read like the spec.</summary>
public static class TrackingApi
{
    public const string PublicTrack = "/api/v1/public/track";

    /// <summary>Starts a tracking scenario from nothing: the after-sales reset (orders, messages, templates), the tracking and review settings back to the defaults, the settings caches dropped.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await AftersalesApi.ResetAsync(factory);
        await factory.ExecuteAsync(
            """
            UPDATE masterdata.settings SET tracking_msg_created = true, tracking_msg_ready = true, tracking_msg_scheduled = true, tracking_msg_installed = true, tracking_msg_production = true, tracking_msg_quality = true, tracking_msg_delivered = true, tracking_show_balance = true,
                review_requests_enabled = true, review_request_delay_days = 1, review_link_valid_days = 60;
            """);
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["settings", "master-data"]);
    }

    public static Task<string> TokenOfAsync(ApiFactory factory, Guid orderId) => factory.ScalarAsync($"SELECT coalesce(tracking_token, '') FROM sales.orders WHERE id = '{orderId}'");

    public static Task<long> MessagesAsync(ApiFactory factory, Guid orderId, string template) =>
        factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE subject_type = 'orders' AND subject_id = '{orderId}' AND template_code = '{template}'");

    public static Task<HttpResponseMessage> PublicAsync(HttpClient client, string token) => client.GetAsync($"{PublicTrack}/{token}");

    public static async Task<JsonElement> PublicOkAsync(HttpClient client, string token)
    {
        var response = await PublicAsync(client, token);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> LookupAsync(HttpClient client, string? orderNo, string? phone, string? website = null, string? email = null) =>
        client.PostAsJsonAsync($"{PublicTrack}/lookup", new { orderNo, phone, website, email });

    public static Task<HttpResponseMessage> StateAsync(HttpClient client, Guid orderId) => client.GetAsync($"/api/v1/orders/{orderId}/tracking");

    public static async Task<JsonElement> StateOkAsync(HttpClient client, Guid orderId)
    {
        var response = await StateAsync(client, orderId);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> ActionAsync(HttpClient client, Guid orderId, string verb, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"/api/v1/orders/{orderId}/tracking/{verb}", etag);

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, Guid orderId) => client.PostAsync($"/api/v1/orders/{orderId}/tracking/send", null);

    public static string StepStatus(JsonElement page, int stage) => page.GetProperty("timeline")[stage].GetProperty("status").GetString()!;

    public static string? StepOn(JsonElement page, int stage) => page.GetProperty("timeline")[stage].GetProperty("on") is { ValueKind: JsonValueKind.String } on ? on.GetString() : null;
}
