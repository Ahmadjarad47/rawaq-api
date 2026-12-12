using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Reviews;

/// <summary>S25.1 to S25.5: the pending review prepared when an order is installed, the daily request, the delay of zero, the switch, the customer without a phone.</summary>
[Collection(ApiCollection.Name)]
public sealed class ReviewRequestTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ReviewsApi.ResetAsync(factory);

    public Task DisposeAsync() => ReviewsApi.ResetAsync(factory);

    [Fact]
    public async Task S25_1_an_order_reaching_stage_5_gets_one_pending_review_and_going_back_and_forward_adds_no_second_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var (id, _, team) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2);

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.reviews WHERE order_id = '{id}' AND status = 'pending' AND request_count = 0 AND requested_at IS NULL"));
        Assert.Equal(team.ToString(), await factory.ScalarAsync($"SELECT team_id FROM aftersales.reviews WHERE order_id = '{id}'"));
        Assert.Equal(OrdersApi.Today(), await factory.ScalarAsync($"SELECT installed_on::text FROM aftersales.reviews WHERE order_id = '{id}'"));
        Assert.Matches("^[0-9a-f]{32}$", await ReviewsApi.TokenOfOrderAsync(factory, id));
        Assert.False(string.IsNullOrWhiteSpace(await factory.ScalarAsync($"SELECT family FROM aftersales.reviews WHERE order_id = '{id}'")));
        var token = await ReviewsApi.TokenOfOrderAsync(factory, id);

        Assert.True((await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), 4)).IsSuccessStatusCode);
        Assert.True((await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), 5)).IsSuccessStatusCode);

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.reviews WHERE order_id = '{id}'"));
        Assert.Equal(token, await ReviewsApi.TokenOfOrderAsync(factory, id));
        var order = await OrdersApi.GetAsync(owner, id);
        Assert.Equal("pending", order.GetProperty("review").GetProperty("status").GetString());
    }

    [Fact]
    public async Task S25_2_the_daily_task_after_the_delay_queues_the_request_message_and_a_second_run_adds_nothing()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 2);

        // The same day: the delay of one day has not passed yet.
        await ReviewsApi.RunTaskAsync(factory);
        Assert.Equal("pending", await ReviewsApi.StatusOfOrderAsync(factory, id));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request'"));

        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-1)}' WHERE order_id = '{id}'");
        await ReviewsApi.RunTaskAsync(factory);

        var token = await ReviewsApi.TokenOfOrderAsync(factory, id);
        Assert.Equal("requested", await ReviewsApi.StatusOfOrderAsync(factory, id));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.reviews WHERE order_id = '{id}' AND request_count = 1 AND requested_at IS NOT NULL AND expires_on = '{OrdersApi.DaysFromToday(60)}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request' AND subject_type = 'orders' AND subject_id = '{id}' AND dedupe_key = 'review:{id}:1'"));
        Assert.Contains("/review/" + token, await factory.ScalarAsync("SELECT body FROM messaging.outbound_messages WHERE template_code = 'reviews-request'"), StringComparison.Ordinal);

        await ReviewsApi.RunTaskAsync(factory);

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request'"));
    }

    [Fact]
    public async Task S25_3_a_delay_of_zero_queues_the_message_as_the_order_reaches_stage_5()
    {
        await factory.ExecuteAsync("UPDATE masterdata.settings SET review_request_delay_days = 0");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);

        Assert.Equal("requested", await ReviewsApi.StatusOfOrderAsync(factory, id));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request' AND dedupe_key = 'review:{id}:1'"));
    }

    [Fact]
    public async Task S25_4_with_the_requests_switched_off_no_message_goes_and_the_review_stays_pending()
    {
        await factory.ExecuteAsync("UPDATE masterdata.settings SET review_requests_enabled = false, review_request_delay_days = 0");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-5)}' WHERE order_id = '{id}'");

        var summary = await ReviewsApi.RunTaskAsync(factory);

        Assert.Contains("متوقفة", summary, StringComparison.Ordinal);
        Assert.Equal("pending", await ReviewsApi.StatusOfOrderAsync(factory, id));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request'"));
    }

    [Fact]
    public async Task S25_5_a_customer_without_a_usable_phone_stays_pending_and_the_list_says_no_phone()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET installed_on = '{OrdersApi.DaysFromToday(-3)}' WHERE order_id = '{id}'");
        var customer = await factory.ScalarAsync($"SELECT customer_id FROM sales.orders WHERE id = '{id}'");
        var phone = await factory.ScalarAsync($"SELECT phone FROM crm.customers WHERE id = '{customer}'");
        await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '1234567' WHERE id = '{customer}'");
        try
        {
            var summary = await ReviewsApi.RunTaskAsync(factory);

            Assert.Contains("تخطّي 1", summary, StringComparison.Ordinal);
            Assert.Equal("pending", await ReviewsApi.StatusOfOrderAsync(factory, id));
            Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM messaging.outbound_messages WHERE template_code = 'reviews-request'"));
            var row = (await ReviewsApi.ListAsync(owner, "?status=pending")).GetProperty("items").EnumerateArray().Single(r => r.GetProperty("orderId").GetGuid() == id);
            Assert.True(row.GetProperty("noPhone").GetBoolean());
        }
        finally
        {
            await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '{phone}' WHERE id = '{customer}'");
        }
    }
}
