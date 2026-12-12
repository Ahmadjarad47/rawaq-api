using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Reviews;

/// <summary>S25.11 to S25.13 and S25.17: the office moderates (consent, the public list and its cache, hiding keeps the stats), the public list has no private data, the permissions and If-Match.</summary>
[Collection(ApiCollection.Name)]
public sealed class ModerationTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ReviewsApi.ResetAsync(factory);

    public Task DisposeAsync() => ReviewsApi.ResetAsync(factory);

    [Fact]
    public async Task S25_11_approving_without_the_consent_is_409_and_with_it_the_review_is_approved_and_appears_in_the_public_list()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (_, _, noConsent, tokenA) = await ReviewsApi.RequestedAsync(factory, owner, products);
        var (_, _, withConsent, tokenB) = await ReviewsApi.RequestedAsync(factory, owner, products);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, tokenA, 5, "جيد", "سامي", consent: false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, tokenB, 5, "ممتاز جداً", "هدى", consent: true)).StatusCode);
        Assert.Empty((await ReviewsApi.PublicListAsync(visitor)).EnumerateArray());

        var refused = await ReviewsApi.ModerateAsync(owner, noConsent, ReviewsApi.Etag(await ReviewsApi.ReviewAsync(owner, noConsent)), "approve");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Review.NoConsent", await AftersalesApi.CodeOf(refused));

        var approved = await ReviewsApi.ModerateAsync(owner, withConsent, ReviewsApi.Etag(await ReviewsApi.ReviewAsync(owner, withConsent)), "approve", "نشر بعد المراجعة");
        var body = await IdentityApi.JsonAsync(approved);

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.NotNull(approved.Headers.ETag);
        Assert.Equal("approved", body.GetProperty("status").GetString());
        Assert.Equal("نشر بعد المراجعة", body.GetProperty("moderationNote").GetString());
        var list = (await ReviewsApi.PublicListAsync(visitor)).EnumerateArray().ToList();
        var item = Assert.Single(list);
        Assert.Equal("هدى", item.GetProperty("displayName").GetString());
        Assert.Equal(5, item.GetProperty("rating").GetInt32());
        Assert.Equal("ممتاز جداً", item.GetProperty("comment").GetString());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.reviews WHERE id = '{withConsent}' AND moderated_at IS NOT NULL AND moderated_by IS NOT NULL"));
        Assert.Equal("submitted", await factory.ScalarAsync($"SELECT status FROM aftersales.reviews WHERE id = '{noConsent}'"));
    }

    [Fact]
    public async Task S25_12_hiding_a_published_review_drops_it_from_the_public_list_at_once_but_the_team_stats_still_count_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (orderId, _, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2);
        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-1)}' WHERE order_id = '{orderId}'");
        await ReviewsApi.RunTaskAsync(factory);
        var token = await ReviewsApi.TokenOfOrderAsync(factory, orderId);
        var reviewId = await ReviewsApi.IdOfOrderAsync(factory, orderId);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, token, 4)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.ModerateAsync(owner, reviewId, ReviewsApi.Etag(await ReviewsApi.ReviewAsync(owner, reviewId)), "approve")).StatusCode);
        Assert.Single((await ReviewsApi.PublicListAsync(visitor)).EnumerateArray()); // warms the cache

        var hidden = await ReviewsApi.ModerateAsync(owner, reviewId, ReviewsApi.Etag(await ReviewsApi.ReviewAsync(owner, reviewId)), "hide", "كلام غير لائق");

        Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        Assert.Empty((await ReviewsApi.PublicListAsync(visitor)).EnumerateArray());
        using var scope = factory.Services.CreateScope();
        var today = DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var stats = await scope.ServiceProvider.GetRequiredService<IReviewStats>().ForTeamsAsync(today, today, CancellationToken.None);
        var mine = Assert.Single(stats, s => s.TeamId == team);
        Assert.Equal(1, mine.Count);
        Assert.Equal(4.00m, mine.Average);
        var none = await scope.ServiceProvider.GetRequiredService<IReviewStats>().ForTeamsAsync(today.AddDays(1), today.AddDays(3), CancellationToken.None);
        Assert.DoesNotContain(none, s => s.TeamId == team);

        // A hidden review can be approved again (the customer's consent still holds); an approved one cannot be approved twice.
        var again = await ReviewsApi.ModerateAsync(owner, reviewId, ReviewsApi.Etag(await ReviewsApi.ReviewAsync(owner, reviewId)), "approve");
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var twice = await ReviewsApi.ModerateAsync(owner, reviewId, ReviewsApi.Etag(await ReviewsApi.ReviewAsync(owner, reviewId)), "approve");
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("Review.InvalidTransition", await AftersalesApi.CodeOf(twice));
    }

    [Fact]
    public async Task S25_13_the_public_list_has_only_the_display_fields_newest_first_and_honours_limit_and_min_rating()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        await ReviewsApi.PublishedAsync(factory, owner, products, 5, "الأول", "نور");
        await ReviewsApi.PublishedAsync(factory, owner, products, 3, "الثاني", "علي");
        await ReviewsApi.PublishedAsync(factory, owner, products, 4, "الثالث", "دانة");

        var response = await visitor.GetAsync(ReviewsApi.PublicReviews);
        var all = await IdentityApi.JsonAsync(response);
        var raw = all.GetRawText();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
        Assert.Equal(["الثالث", "الثاني", "الأول"], all.EnumerateArray().Select(r => r.GetProperty("comment").GetString()));
        foreach (var item in all.EnumerateArray())
        {
            Assert.Equal(["city", "comment", "displayName", "family", "rating", "submittedOn"], item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        }

        var names = AftersalesApi.PropertyNames(all).Select(n => n.ToLowerInvariant()).ToList();
        Assert.DoesNotContain(names, n => n.Contains("phone", StringComparison.Ordinal) || n.Contains("orderno", StringComparison.Ordinal) || n == "orderid" || n == "id" || n.Contains("price", StringComparison.Ordinal));
        var orderNo = await factory.ScalarAsync("SELECT min(order_no) FROM sales.orders");
        Assert.DoesNotContain(orderNo, raw, StringComparison.Ordinal);
        Assert.Equal(2, (await ReviewsApi.PublicListAsync(visitor, "?limit=2")).GetArrayLength());
        Assert.Equal(2, (await ReviewsApi.PublicListAsync(visitor, "?minRating=4")).GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.GetAsync($"{ReviewsApi.PublicReviews}?limit=25")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.GetAsync($"{ReviewsApi.PublicReviews}?limit=0")).StatusCode);
    }

    [Fact]
    public async Task S25_17_moderating_without_if_match_is_428_without_aftersales_edit_403_and_the_list_without_a_sign_in_401()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (_, _, reviewId, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, token, 5)).StatusCode);
        var review = await ReviewsApi.ReviewAsync(owner, reviewId);
        using var viewer = AftersalesApi.ClientWith(factory, "aftersales.view");
        using var nobody = AftersalesApi.ClientWith(factory, "orders.view");
        using var editor = AftersalesApi.ClientWith(factory, "aftersales.view", "aftersales.edit");

        Assert.Equal((HttpStatusCode)428, (await ReviewsApi.ModerateAsync(owner, reviewId, null!, "approve")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewsApi.ModerateAsync(viewer, reviewId, ReviewsApi.Etag(review), "approve")).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await ReviewsApi.ModerateAsync(owner, reviewId, "\"1\"", "approve")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReviewsApi.ModerateAsync(owner, reviewId, ReviewsApi.Etag(review), "delete")).StatusCode);
        foreach (var url in new[] { ReviewsApi.Reviews, $"{ReviewsApi.Reviews}/{reviewId}", $"{ReviewsApi.Reviews}/summary" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(url)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.ModerateAsync(editor, reviewId, ReviewsApi.Etag(review), "hide")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewsApi.ManualRequestAsync(editor, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ReviewsApi.ManualRequestAsync(visitor, Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task The_admin_list_filters_by_status_stars_and_text_and_the_detail_has_the_private_link_and_no_phone()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (_, orderNo, lowId, lowToken) = await ReviewsApi.RequestedAsync(factory, owner, products);
        await ReviewsApi.PublishedAsync(factory, owner, products, 5, "خدمة رائعة", "مريم");
        await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, lowToken, 2, "متأخرين كثير", "ماجد")).StatusCode);

        Assert.Equal(3, (await ReviewsApi.ListAsync(owner)).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ReviewsApi.ListAsync(owner, "?status=pending")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ReviewsApi.ListAsync(owner, "?status=approved")).GetProperty("total").GetInt32());
        Assert.Equal(lowId, (await ReviewsApi.ListAsync(owner, "?rating=2")).GetProperty("items")[0].GetProperty("id").GetString());
        Assert.Equal(1, (await ReviewsApi.ListAsync(owner, $"?q={Uri.EscapeDataString("متأخرين")}")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ReviewsApi.ListAsync(owner, $"?q={orderNo}")).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{ReviewsApi.Reviews}?status=wrong")).StatusCode);

        var detail = await ReviewsApi.ReviewAsync(owner, lowId);
        Assert.EndsWith("/review/" + lowToken, detail.GetProperty("publicUrl").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(AftersalesApi.PropertyNames(detail).Select(n => n.ToLowerInvariant()), n => n != "nophone" && n.Contains("phone", StringComparison.Ordinal));
        var summary = await IdentityApi.JsonAsync(await owner.GetAsync($"{ReviewsApi.Reviews}/summary"));
        Assert.Equal(2, summary.GetProperty("count").GetInt32());
        Assert.Equal(3.5m, summary.GetProperty("average").GetDecimal());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE after::text LIKE '%" + lowToken + "%'"));
    }
}
