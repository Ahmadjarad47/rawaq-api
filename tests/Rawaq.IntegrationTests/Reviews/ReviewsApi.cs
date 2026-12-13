using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Reviews;

/// <summary>HTTP and database helpers so the part 25 scenarios read like the spec.</summary>
public static class ReviewsApi
{
    public const string Reviews = "/api/v1/reviews";
    public const string PublicReviews = "/api/v1/public/reviews";
    public const string Google = "https://g.page/r/rawaq-test/review";

    /// <summary>Starts a review scenario from nothing: the after-sales reset (orders, so reviews), the review settings back to the defaults and the caches of the settings and the public list dropped.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await AftersalesApi.ResetAsync(factory);
        await factory.ExecuteAsync("UPDATE masterdata.settings SET review_requests_enabled = true, review_request_delay_days = 1, review_link_valid_days = 60, google_review_url = NULL;");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["settings", "master-data", "reviews-public"]);
    }

    public static Task SetGoogleAsync(ApiFactory factory, string? url) =>
        factory.ExecuteAsync(url is null ? "UPDATE masterdata.settings SET google_review_url = NULL" : $"UPDATE masterdata.settings SET google_review_url = '{url}'");

    public static Task<string> TokenOfOrderAsync(ApiFactory factory, Guid orderId) => factory.ScalarAsync($"SELECT public_token FROM aftersales.reviews WHERE order_id = '{orderId}'");

    public static Task<string> IdOfOrderAsync(ApiFactory factory, Guid orderId) => factory.ScalarAsync($"SELECT id FROM aftersales.reviews WHERE order_id = '{orderId}'");

    public static Task<string> StatusOfOrderAsync(ApiFactory factory, Guid orderId) => factory.ScalarAsync($"SELECT status FROM aftersales.reviews WHERE order_id = '{orderId}'");

    /// <summary>Runs the daily task of the review requests now.</summary>
    public static async Task<string> RunTaskAsync(ApiFactory factory)
    {
        var result = await factory.Services.GetRequiredService<DailyTaskRunner>().RunNowAsync("reviews-requests", CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        return result.Value.Summary ?? string.Empty;
    }

    /// <summary>An order installed by hand whose request has gone out: the install day moved back a day and the daily task run. Returns the order and the private token.</summary>
    public static async Task<(Guid OrderId, string OrderNo, string ReviewId, string Token)> RequestedAsync(ApiFactory factory, HttpClient owner, ProductRefs products)
    {
        var (id, no) = await AftersalesApi.InstalledManuallyAsync(owner, products, 2);
        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-1)}' WHERE order_id = '{id}'");
        await RunTaskAsync(factory);
        Assert.Equal("requested", await StatusOfOrderAsync(factory, id));
        return (id, no, await IdOfOrderAsync(factory, id), await TokenOfOrderAsync(factory, id));
    }

    public static Task<HttpResponseMessage> PublicAsync(HttpClient client, string token) => client.GetAsync($"{PublicReviews}/{token}");

    public static Task<HttpResponseMessage> SubmitAsync(HttpClient client, string token, int? rating = 5, string? comment = "تركيب ممتاز وفريق محترم.", string? displayName = "أحمد", bool consent = true, string? website = null) =>
        client.PostAsJsonAsync($"{PublicReviews}/{token}", new { rating, comment, displayName, consentPublish = consent, website });

    public static async Task<JsonElement> ReviewAsync(HttpClient client, string id)
    {
        var response = await client.GetAsync($"{Reviews}/{id}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static string Etag(JsonElement review) => $"\"{review.GetProperty("version").GetUInt32()}\"";

    public static Task<HttpResponseMessage> ModerateAsync(HttpClient client, string id, string etag, string action, string? note = null) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Reviews}/{id}/moderation", etag, new { action, note });

    public static async Task<JsonElement> PublicListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"{PublicReviews}{query}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"{Reviews}{query}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> ManualRequestAsync(HttpClient client, Guid orderId) => client.PostAsync($"/api/v1/orders/{orderId}/review-request", null);

    /// <summary>A submitted and published review: requested, submitted with consent, approved.</summary>
    public static async Task<string> PublishedAsync(ApiFactory factory, HttpClient owner, ProductRefs products, int rating = 5, string comment = "تركيب ممتاز وفريق محترم.", string name = "أحمد")
    {
        var (_, _, reviewId, token) = await RequestedAsync(factory, owner, products);
        using var visitor = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.OK, (await SubmitAsync(visitor, token, rating, comment, name)).StatusCode);
        var approved = await ModerateAsync(owner, reviewId, Etag(await ReviewAsync(owner, reviewId)), "approve");
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        return reviewId;
    }
}
