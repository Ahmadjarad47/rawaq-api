using System.Net;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Reviews;

/// <summary>S25.14, S25.15 and S25.18: the manual request for an old installed order, the summary the office reads, and the settings.</summary>
[Collection(ApiCollection.Name)]
public sealed class ManualRequestTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ReviewsApi.ResetAsync(factory);

    public Task DisposeAsync() => ReviewsApi.ResetAsync(factory);

    [Fact]
    public async Task S25_14_a_manual_request_for_an_old_installed_order_makes_the_row_and_the_message_the_fourth_is_409_and_an_order_at_stage_4_is_409()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        await factory.ExecuteAsync($"DELETE FROM aftersales.reviews WHERE order_id = '{id}'"); // an order installed before the part existed

        var first = await ReviewsApi.ManualRequestAsync(owner, id);
        var body = await IdentityApi.JsonAsync(first);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("requested", body.GetProperty("status").GetString());
        Assert.Equal(1, body.GetProperty("requestCount").GetInt32());
        Assert.EndsWith("/review/" + await ReviewsApi.TokenOfOrderAsync(factory, id), body.GetProperty("publicUrl").GetString(), StringComparison.Ordinal);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE dedupe_key = 'review:{id}:1'"));

        Assert.Equal(2, (await IdentityApi.JsonAsync(await ReviewsApi.ManualRequestAsync(owner, id))).GetProperty("requestCount").GetInt32());
        Assert.Equal(3, (await IdentityApi.JsonAsync(await ReviewsApi.ManualRequestAsync(owner, id))).GetProperty("requestCount").GetInt32());
        var fourth = await ReviewsApi.ManualRequestAsync(owner, id);
        Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);
        Assert.Equal("Review.TooManyRequests", await AftersalesApi.CodeOf(fourth));
        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request' AND subject_id = '{id}'"));

        var (early, _) = await AftersalesApi.OrderAtDeliveredAsync(owner, products, 1);
        var notInstalled = await ReviewsApi.ManualRequestAsync(owner, early);
        Assert.Equal(HttpStatusCode.Conflict, notInstalled.StatusCode);
        Assert.Equal("Review.OrderNotInstalled", await AftersalesApi.CodeOf(notInstalled));
        Assert.Equal(HttpStatusCode.NotFound, (await ReviewsApi.ManualRequestAsync(owner, Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task A_manual_request_for_a_submitted_review_is_409_for_a_cancelled_order_409_and_for_a_customer_without_a_phone_409_with_nothing_saved()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (submittedOrder, _, _, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, token, 5)).StatusCode);
        var (cancelled, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        Assert.True((await OrdersApi.CancelAsync(owner, cancelled, OrdersApi.Etag(await OrdersApi.GetAsync(owner, cancelled)))).IsSuccessStatusCode);
        var (noPhone, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var customer = await factory.ScalarAsync($"SELECT customer_id FROM sales.orders WHERE id = '{noPhone}'");
        var phone = await factory.ScalarAsync($"SELECT phone FROM crm.customers WHERE id = '{customer}'");
        await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '1234567' WHERE id = '{customer}'");
        try
        {
            var done = await ReviewsApi.ManualRequestAsync(owner, submittedOrder);
            Assert.Equal("Review.AlreadySubmitted", await AftersalesApi.CodeOf(done));
            Assert.Equal("Review.OrderNotInstalled", await AftersalesApi.CodeOf(await ReviewsApi.ManualRequestAsync(owner, cancelled)));
            var none = await ReviewsApi.ManualRequestAsync(owner, noPhone);
            Assert.Equal(HttpStatusCode.Conflict, none.StatusCode);
            Assert.Equal("Review.NoRecipient", await AftersalesApi.CodeOf(none));
            Assert.Equal("pending", await ReviewsApi.StatusOfOrderAsync(factory, noPhone));
            Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM aftersales.reviews WHERE order_id = '{noPhone}' AND request_count > 0"));
        }
        finally
        {
            await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '{phone}' WHERE id = '{customer}'");
        }
    }

    [Fact]
    public async Task S25_15_the_summary_has_the_distribution_the_average_and_the_team_numbers_that_match_the_data()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var team = Guid.Empty;
        foreach (var stars in new[] { 5, 4, 3 })
        {
            var (id, _, t) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 1);
            team = t;
            await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-1)}' WHERE order_id = '{id}'");
            await ReviewsApi.RunTaskAsync(factory);
            Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, await ReviewsApi.TokenOfOrderAsync(factory, id), stars)).StatusCode);
        }

        var (waiting, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-1)}' WHERE order_id = '{waiting}'");
        await ReviewsApi.RunTaskAsync(factory);

        var summary = await IdentityApi.JsonAsync(await owner.GetAsync($"{ReviewsApi.Reviews}/summary?from={OrdersApi.Today()}&to={OrdersApi.Today()}"));

        Assert.Equal(3, summary.GetProperty("count").GetInt32());
        Assert.Equal(4.0m, summary.GetProperty("average").GetDecimal());
        Assert.Equal([0, 0, 1, 1, 1], summary.GetProperty("distribution").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal(0.75m, summary.GetProperty("responseRate").GetDecimal());
        var byTeam = Assert.Single(summary.GetProperty("byTeam").EnumerateArray());
        Assert.Equal(team, byTeam.GetProperty("teamId").GetGuid());
        Assert.Equal(3, byTeam.GetProperty("count").GetInt32());
        Assert.Equal(4.0m, byTeam.GetProperty("average").GetDecimal());
        Assert.False(string.IsNullOrWhiteSpace(byTeam.GetProperty("name").GetString()));
        var empty = await IdentityApi.JsonAsync(await owner.GetAsync($"{ReviewsApi.Reviews}/summary?from={OrdersApi.DaysFromToday(10)}&to={OrdersApi.DaysFromToday(12)}"));
        Assert.Equal(0, empty.GetProperty("count").GetInt32());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("average").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{ReviewsApi.Reviews}/summary?from={OrdersApi.DaysFromToday(2)}&to={OrdersApi.Today()}")).StatusCode);
    }

    [Fact]
    public async Task S25_18_the_review_settings_refuse_an_http_link_and_the_other_limits_and_save_a_good_set()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var settings = await owner.GetAsync("/api/v1/settings");
        var body = await IdentityApi.JsonAsync(settings);
        var etag = settings.Headers.ETag!.ToString();
        Assert.True(body.GetProperty("reviews").GetProperty("enabled").GetBoolean());
        Assert.Equal(1, body.GetProperty("reviews").GetProperty("delayDays").GetInt32());
        Assert.Equal(60, body.GetProperty("reviews").GetProperty("linkValidDays").GetInt32());

        var bad = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/reviews", etag, new { enabled = true, delayDays = 1, linkValidDays = 60, googleReviewUrl = "http://g.page/r/x" });
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Settings.ReviewsInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["googleReviewUrl"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        var limits = await IdentityApi.JsonAsync(await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/reviews", etag, new { enabled = false, delayDays = 15, linkValidDays = 6, googleReviewUrl = "https://" + new string('a', 300) }));
        Assert.Equal(["delayDays", "linkValidDays", "googleReviewUrl"], limits.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/reviews", null, new { enabled = true, delayDays = 1, linkValidDays = 60, googleReviewUrl = (string?)null })).StatusCode);

        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/reviews", etag, new { enabled = false, delayDays = 3, linkValidDays = 30, googleReviewUrl = ReviewsApi.Google });
        var saved = (await IdentityApi.JsonAsync(ok)).GetProperty("reviews");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.False(saved.GetProperty("enabled").GetBoolean());
        Assert.Equal(3, saved.GetProperty("delayDays").GetInt32());
        Assert.Equal(30, saved.GetProperty("linkValidDays").GetInt32());
        Assert.Equal(ReviewsApi.Google, saved.GetProperty("googleReviewUrl").GetString());
        using var viewer = AftersalesApi.ClientWith(factory, "aftersales.view");
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(viewer, HttpMethod.Put, "/api/v1/settings/reviews", "\"1\"", new { enabled = true, delayDays = 1, linkValidDays = 60, googleReviewUrl = (string?)null })).StatusCode);
    }

    [Fact]
    public async Task A_team_that_has_reviews_cannot_be_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 1);

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.reviews WHERE order_id = '{id}' AND team_id = '{team}'"));
        var etag = (await owner.GetAsync($"/api/v1/teams/{team}")).Headers.ETag!.ToString();
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/teams/{team}", etag);
        Assert.Equal(HttpStatusCode.Conflict, deleted.StatusCode);
    }
}
