using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Reviews;

/// <summary>S25.6 to S25.10 and S25.16: the public review page and the submit (states, the Google link for every rating, the low-rating alert, once only, expiry, the shape rules, the bot trap and the rate limit).</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicReviewTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ReviewsApi.ResetAsync(factory);

    public Task DisposeAsync() => ReviewsApi.ResetAsync(factory);

    [Fact]
    public async Task S25_6_a_pending_review_is_404_a_requested_one_is_open_and_the_page_has_no_private_data_and_is_not_cached_or_indexed()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (pendingOrder, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var pendingToken = await ReviewsApi.TokenOfOrderAsync(factory, pendingOrder);
        var (_, orderNo, _, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        using var visitor = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.NotFound, (await ReviewsApi.PublicAsync(visitor, pendingToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReviewsApi.PublicAsync(visitor, new string('a', 32))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReviewsApi.PublicAsync(visitor, "not-a-token")).StatusCode);

        var response = await ReviewsApi.PublicAsync(visitor, token);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var raw = body.GetRawText();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("noindex", response.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal("open", body.GetProperty("state").GetString());
        Assert.Equal(2, body.GetProperty("doorCount").GetInt32());
        Assert.Equal(["companyName", "companyNameEn", "doorCount", "googleReviewUrl", "installedOn", "rating", "state"], body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(orderNo, raw, StringComparison.Ordinal);
        var customerPhone = await factory.ScalarAsync("SELECT phone FROM crm.customers ORDER BY created_at LIMIT 1");
        Assert.DoesNotContain(customerPhone.Trim(), raw, StringComparison.Ordinal);
        var names = AftersalesApi.PropertyNames(body).Select(n => n.ToLowerInvariant()).ToList();
        Assert.DoesNotContain(names, n => n.Contains("price", StringComparison.Ordinal) || n.Contains("phone", StringComparison.Ordinal) || n.Contains("customer", StringComparison.Ordinal) || n.Contains("orderno", StringComparison.Ordinal));
    }

    [Fact]
    public async Task S25_7_a_review_of_five_three_and_one_stars_all_get_the_google_link_and_without_a_link_in_the_settings_none_is_returned()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        await ReviewsApi.SetGoogleAsync(factory, ReviewsApi.Google);

        foreach (var stars in new[] { 5, 3, 1 })
        {
            var (_, _, _, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
            var response = await ReviewsApi.SubmitAsync(visitor, token, stars, "رأيي بصراحة.", "ليلى", consent: stars > 3);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(ReviewsApi.Google, (await IdentityApi.JsonAsync(response)).GetProperty("googleReviewUrl").GetString());
        }

        await ReviewsApi.SetGoogleAsync(factory, null);
        var (_, _, _, last) = await ReviewsApi.RequestedAsync(factory, owner, products);
        var none = await IdentityApi.JsonAsync(await ReviewsApi.SubmitAsync(visitor, last, 5));
        Assert.Equal(JsonValueKind.Null, none.GetProperty("googleReviewUrl").ValueKind);

        // After the submit the page itself says so, with the stars given.
        await ReviewsApi.SetGoogleAsync(factory, ReviewsApi.Google);
        var page = await IdentityApi.JsonAsync(await ReviewsApi.PublicAsync(visitor, last));
        Assert.Equal("submitted", page.GetProperty("state").GetString());
        Assert.Equal(5, page.GetProperty("rating").GetInt32());
        Assert.Equal(ReviewsApi.Google, page.GetProperty("googleReviewUrl").GetString());
    }

    [Fact]
    public async Task S25_8_a_review_of_two_stars_notifies_the_staff_with_aftersales_view_and_three_stars_does_not()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (_, orderNo, reviewId, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        var (_, _, _, fine) = await ReviewsApi.RequestedAsync(factory, owner, products);

        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, fine, 3)).StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE kind = 'reviews-low'"));
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, token, 2)).StatusCode);

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.notifications WHERE kind = 'reviews-low' AND audience_permission = 'aftersales.view' AND dedupe_key = 'review-low:{reviewId}' AND link = '/admin/aftersales?tab=reviews&review={reviewId}'"));
        Assert.Contains(orderNo, await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE kind = 'reviews-low'"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task S25_9_a_second_submit_is_409_and_after_the_last_day_it_is_410_and_the_page_says_expired()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (_, _, _, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        var (expiredOrder, _, _, late) = await ReviewsApi.RequestedAsync(factory, owner, products);

        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, token, 4)).StatusCode);
        var again = await ReviewsApi.SubmitAsync(visitor, token, 1, "غيّرت رأيي.");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Review.AlreadySubmitted", await AftersalesApi.CodeOf(again));
        Assert.Equal("4", await factory.ScalarAsync($"SELECT rating FROM aftersales.reviews WHERE public_token = '{token}'"));

        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET expires_on = '{OrdersApi.DaysFromToday(-1)}' WHERE order_id = '{expiredOrder}'");
        var expired = await ReviewsApi.SubmitAsync(visitor, late, 5);

        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        Assert.Equal("Review.Expired", await AftersalesApi.CodeOf(expired));
        Assert.Equal("expired", (await IdentityApi.JsonAsync(await ReviewsApi.PublicAsync(visitor, late))).GetProperty("state").GetString());
        Assert.Equal("requested", await ReviewsApi.StatusOfOrderAsync(factory, expiredOrder));
    }

    [Fact]
    public async Task S25_10_six_stars_is_400_with_the_failed_rule_and_a_filled_trap_field_is_204_and_changes_nothing()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (orderId, _, _, token) = await ReviewsApi.RequestedAsync(factory, owner, products);

        var bad = await ReviewsApi.SubmitAsync(visitor, token, 6, new string('ع', 1001), new string('ا', 61));
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Review.Invalid", problem.GetProperty("code").GetString());
        Assert.Equal(["rating", "comment", "displayName"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        var missing = await IdentityApi.JsonAsync(await ReviewsApi.SubmitAsync(visitor, token, rating: null));
        Assert.Equal(["rating"], missing.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));

        var trapped = await ReviewsApi.SubmitAsync(visitor, token, 5, website: "https://spam.example");

        Assert.Equal(HttpStatusCode.NoContent, trapped.StatusCode);
        Assert.Equal("requested", await ReviewsApi.StatusOfOrderAsync(factory, orderId));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM aftersales.reviews WHERE rating IS NOT NULL"));
    }

    [Fact]
    public async Task The_display_name_of_a_company_defaults_to_customer_not_to_the_word_company_and_the_consent_is_not_assumed()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (orderId, _, reviewId, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        var customerName = await factory.ScalarAsync($"SELECT c.name FROM sales.orders o JOIN crm.customers c ON c.id = o.customer_id WHERE o.id = '{orderId}'");

        Assert.Equal(HttpStatusCode.OK, (await visitor.PostAsJsonAsync($"{ReviewsApi.PublicReviews}/{token}", new { rating = 4 })).StatusCode);

        var review = await ReviewsApi.ReviewAsync(owner, reviewId);
        Assert.StartsWith("شركة", customerName, StringComparison.Ordinal);
        Assert.Equal("عميل", review.GetProperty("displayName").GetString());
        Assert.False(review.GetProperty("consentPublish").GetBoolean());
        Assert.Equal("submitted", review.GetProperty("status").GetString());
    }

    [Fact]
    public async Task S25_16_the_eleventh_public_submit_in_a_minute_from_one_address_is_429()
    {
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:PublicWrite:Tokens", "10").UseSetting("RateLimiting:PublicWrite:PerMinute", "10"));
        using var visitor = factory.CreateBareClient(limited);
        var codes = new List<HttpStatusCode>();

        for (var i = 0; i < 11; i++)
        {
            codes.Add((await ReviewsApi.SubmitAsync(visitor, new string('c', 32))).StatusCode);
        }

        Assert.All(codes.Take(10), c => Assert.Equal(HttpStatusCode.NotFound, c));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[10]);
    }
}
