using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>S27.13 to S27.15: the public lookup by order number and phone (any phone shape, one answer for every miss, the same minimum answer time, the shape rules, the bot trap and the rate limit).</summary>
[Collection(ApiCollection.Name)]
public sealed class TrackingLookupTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => TrackingApi.ResetAsync(factory);

    public Task DisposeAsync() => TrackingApi.ResetAsync(factory);

    [Fact]
    public async Task S27_13_the_number_and_the_phone_in_any_shape_give_the_token_and_a_wrong_phone_is_404_and_both_take_at_least_600_ms()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var no = order.GetProperty("no").GetString()!;
        var digits = await factory.ScalarAsync($"SELECT c.phone_digits FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id WHERE o.id = '{id}'");
        var local = digits[^8..];
        var token = await TrackingApi.TokenOfAsync(factory, id);
        using var visitor = factory.CreateBareClient();

        foreach (var (typed, phone) in new[] { (no, $"+965 {local[..4]} {local[4..]}"), (no.ToLowerInvariant(), "00965" + local), (no[4..], local) })
        {
            var watch = Stopwatch.StartNew();
            var hit = await TrackingApi.LookupAsync(visitor, typed, phone);
            watch.Stop();
            Assert.Equal(HttpStatusCode.OK, hit.StatusCode);
            Assert.Equal(token, (await IdentityApi.JsonAsync(hit)).GetProperty("token").GetString());
            Assert.True(watch.ElapsedMilliseconds >= 590, $"a hit answered in {watch.ElapsedMilliseconds} ms");
        }

        var missWatch = Stopwatch.StartNew();
        var miss = await TrackingApi.LookupAsync(visitor, no, "+965 1111 2222");
        missWatch.Stop();
        Assert.Equal(HttpStatusCode.NotFound, miss.StatusCode);
        Assert.Equal("Tracking.NotFound", await AftersalesApi.CodeOf(miss));
        Assert.True(missWatch.ElapsedMilliseconds >= 590, $"a miss answered in {missWatch.ElapsedMilliseconds} ms");
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, "ORD-2099-99999", local)).StatusCode);
    }

    [Fact]
    public async Task S27_14_a_malformed_number_and_a_short_phone_are_400_with_both_rules_and_a_filled_trap_is_204()
    {
        using var visitor = factory.CreateBareClient();

        var bad = await TrackingApi.LookupAsync(visitor, "12-34", "12345");
        var problem = await IdentityApi.JsonAsync(bad);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Tracking.LookupInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["orderNo", "phone"], problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));

        Assert.Equal(HttpStatusCode.NoContent, (await TrackingApi.LookupAsync(visitor, "ORD-2026-00001", "99887766", website: "https://spam.example")).StatusCode);
    }

    [Fact]
    public async Task S27_15_the_eleventh_lookup_in_a_minute_from_one_address_is_429()
    {
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:PublicWrite:Tokens", "10").UseSetting("RateLimiting:PublicWrite:PerMinute", "10"));
        using var visitor = factory.CreateBareClient(limited);
        // At once: every answer waits 600 ms (R11), so one after the other the bucket would refill a token before the eleventh.
        var answers = await Task.WhenAll(Enumerable.Range(0, 11).Select(_ => TrackingApi.LookupAsync(visitor, "ORD-2099-99999", "99887766")));
        var codes = answers.Select(a => a.StatusCode).ToList();

        Assert.Equal(10, codes.Count(c => c == HttpStatusCode.NotFound));
        Assert.Equal(1, codes.Count(c => c == HttpStatusCode.TooManyRequests));
    }
}
