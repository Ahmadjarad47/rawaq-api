using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Analytics;

/// <summary>HTTP and database helpers so the part 10 scenarios read like the spec.</summary>
public static class AnalyticsApi
{
    public const string HitsUrl = "/api/v1/public/analytics/hits";
    public const string StreamUrl = "/api/v1/analytics/stream";
    public const string DailyUrl = "/api/v1/analytics/daily";
    public const string StoredHitsUrl = "/api/v1/analytics/hits";

    public static readonly string[] Sources = ["google", "instagram", "direct", "whatsapp", "tiktok", "referral"];
    public static readonly string[] Devices = ["mobile", "desktop", "tablet"];
    public static readonly string[] Regions = ["capital", "hawalli", "farwaniya", "ahmadi", "jahra", "mubarak", "unknown"];
    public static readonly string[] Pages = ["home", "doors", "door", "configurator", "projects", "about", "contact", "quote"];
    public static readonly string[] Funnel = ["visit", "catalog", "configurator", "quote", "order"];

    public static string NewSession() => Guid.NewGuid().ToString("N");

    /// <summary>The JSON a beacon sends. A null <paramref name="region"/> leaves the member out.</summary>
    public static string Body(string session, string page = "home", string source = "google", string device = "mobile", string step = "visit", string? region = "hawalli") =>
        JsonSerializer.Serialize(region is null
            ? new Dictionary<string, string> { ["sessionId"] = session, ["page"] = page, ["source"] = source, ["device"] = device, ["step"] = step }
            : new Dictionary<string, string> { ["sessionId"] = session, ["page"] = page, ["source"] = source, ["device"] = device, ["step"] = step, ["region"] = region });

    /// <summary>Posts a body as <c>text/plain</c> (what <c>navigator.sendBeacon</c> sends for a string) unless told otherwise.</summary>
    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string body, string contentType = "text/plain", Action<HttpRequestMessage>? configure = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, HitsUrl) { Content = new StringContent(body, Encoding.UTF8, new MediaTypeHeaderValue(contentType)) };
        configure?.Invoke(request);
        return client.SendAsync(request);
    }

    public static async Task<string> CodeOf(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    public static Task<SseClient> ConnectAsync(HttpClient signedIn) => SseClient.ConnectToAsync(signedIn, StreamUrl, "analytics");

    /// <summary>The next <c>snapshot</c> of the stream, parsed.</summary>
    public static async Task<JsonElement> SnapshotAsync(SseClient stream) => (await stream.NextOfTypeAsync("snapshot")).Json;

    /// <summary>Connects, reads the snapshot and closes: the state of the day as the dashboard would see it now.</summary>
    public static async Task<JsonElement> StateAsync(HttpClient signedIn)
    {
        await using var stream = await ConnectAsync(signedIn);
        return (await SnapshotAsync(stream)).Clone();
    }

    /// <summary>The next <c>hit</c> event (of the given page when one is named).</summary>
    public static async Task<JsonElement> HitOfAsync(SseClient stream, string? page = null, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            var remaining = deadline - DateTime.UtcNow;
            var message = await stream.NextOfTypeAsync("hit", remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(1));
            if (page is null || message.Json.GetProperty("page").GetString() == page)
            {
                return message.Json.Clone();
            }
        }
    }

    public static async Task<bool> WaitAsync(Func<Task<bool>> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return await condition();
    }

    public static Task<bool> WaitForRowsAsync(ApiFactory factory, long expected, string where = "true", TimeSpan? timeout = null) =>
        WaitAsync(async () => await factory.CountAsync($"SELECT count(*) FROM analytics.page_hits WHERE {where}") >= expected, timeout);

    /// <summary>The first day of the current Kuwait month.</summary>
    public static DateOnly MonthStart(int offset = 0)
    {
        var today = DateOnly.ParseExact(Rawaq.IntegrationTests.Identity.IdentityApi.KuwaitToday(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        return new DateOnly(today.Year, today.Month, 1).AddMonths(offset);
    }

    public static string PartitionOf(DateOnly month) => $"page_hits_{month.Year:0000}_{month.Month:00}";

    /// <summary>A second API instance whose clock is the given fake one (the access token is still checked against the real clock).</summary>
    public static WebApplicationFactory<Program> HostWithClock(ApiFactory factory, FakeTimeProvider clock, Action<IWebHostBuilder>? configure = null) =>
        factory.CreateHost(configure: builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            });
            configure?.Invoke(builder);
        });
}
