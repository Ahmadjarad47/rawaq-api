using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Reviews;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>S27.3 to S27.5, S27.10 to S27.12 and S27.18: the public tracking page (what it shows and hides, the dated timeline, the review link, the balance switch, revoke and new link, revalidation).</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicTrackingTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => TrackingApi.ResetAsync(factory);

    public Task DisposeAsync() => TrackingApi.ResetAsync(factory);

    [Fact]
    public async Task S27_3_the_page_has_the_order_number_the_first_name_and_six_steps_and_a_wrong_token_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        using var visitor = factory.CreateBareClient();

        var page = await TrackingApi.PublicOkAsync(visitor, await TrackingApi.TokenOfAsync(factory, id));
        var fullName = await factory.ScalarAsync($"SELECT c.name FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id WHERE o.id = '{id}'");

        Assert.Equal(order.GetProperty("no").GetString(), page.GetProperty("orderNo").GetString());
        // the order's customer is a company: neither "hello company" nor its full name (R3, R4)
        Assert.StartsWith("شركة", fullName, StringComparison.Ordinal);
        Assert.Equal(string.Empty, page.GetProperty("firstName").GetString());
        Assert.Equal("active", page.GetProperty("state").GetString());
        Assert.Equal(6, page.GetProperty("timeline").GetArrayLength());
        Assert.Equal("current", TrackingApi.StepStatus(page, 0));
        Assert.Equal(OrdersApi.Today(), TrackingApi.StepOn(page, 0));
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.PublicAsync(visitor, new string('a', 32))).StatusCode);
        var malformed = await TrackingApi.PublicAsync(visitor, "not-a-token");
        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
        Assert.Equal("Tracking.NotFound", await AftersalesApi.CodeOf(malformed));
    }

    [Fact]
    public async Task S27_4_the_page_has_no_customer_phone_no_full_name_no_site_no_notes_and_no_prices()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var customer = Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1);
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(customer, [OrdersApi.Item(products.Plain, 2, 123.456m)], site: "قسيمة 77 شارع سري", notes: "ملاحظة داخلية سرية"));
        var id = OrdersApi.IdOf(order);
        using var visitor = factory.CreateBareClient();

        var page = await TrackingApi.PublicOkAsync(visitor, await TrackingApi.TokenOfAsync(factory, id));
        var raw = page.GetRawText();
        var phone = await factory.ScalarAsync($"SELECT phone FROM crm.customers WHERE id = '{customer}'");
        var digits = await factory.ScalarAsync($"SELECT phone_digits FROM crm.customers WHERE id = '{customer}'");
        var name = await factory.ScalarAsync($"SELECT name FROM crm.customers WHERE id = '{customer}'");

        Assert.DoesNotContain(phone.Trim(), raw, StringComparison.Ordinal);
        Assert.DoesNotContain(digits[^8..], raw, StringComparison.Ordinal);
        if (name.Trim().Contains(' ', StringComparison.Ordinal))
        {
            Assert.DoesNotContain(name.Trim(), raw, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("قسيمة 77", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("سرية", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("123.456", raw, StringComparison.Ordinal);
        Assert.DoesNotContain(customer.ToString(), raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(id.ToString(), raw, StringComparison.OrdinalIgnoreCase);
        var names = AftersalesApi.PropertyNames(page).Select(n => n.ToLowerInvariant()).ToList();
        Assert.DoesNotContain(names, n => n.Contains("price", StringComparison.Ordinal) || n == "total" || n == "paid" || n.Contains("customer", StringComparison.Ordinal)
            || n == "site" || n == "notes" || n == "address" || n.Contains("payments", StringComparison.Ordinal) || n.Contains("invoice", StringComparison.Ordinal));
    }

    [Fact]
    public async Task S27_5_a_manual_walk_0_1_3_dates_steps_1_and_3_and_leaves_the_jumped_step_2_without_a_day()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var id = OrdersApi.IdOf(await OrdersApi.CreateSimpleAsync(owner, products));
        foreach (var stage in new[] { 1, 3 })
        {
            var response = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), stage);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        using var visitor = factory.CreateBareClient();
        var page = await TrackingApi.PublicOkAsync(visitor, await TrackingApi.TokenOfAsync(factory, id));

        Assert.Equal(["done", "done", "done", "current", "upcoming", "upcoming"], page.GetProperty("timeline").EnumerateArray().Select(s => s.GetProperty("status").GetString()));
        Assert.Equal(OrdersApi.Today(), TrackingApi.StepOn(page, 1));
        Assert.Null(TrackingApi.StepOn(page, 2));
        Assert.Equal(OrdersApi.Today(), TrackingApi.StepOn(page, 3));
        Assert.Null(TrackingApi.StepOn(page, 4));
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM sales.order_stage_events WHERE order_id = '{id}'"));
    }

    [Fact]
    public async Task S27_10_a_requested_review_gives_its_token_and_after_the_submit_none()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _, _, reviewToken) = await ReviewsApi.RequestedAsync(factory, owner, products);
        using var visitor = factory.CreateBareClient();
        var token = await TrackingApi.TokenOfAsync(factory, id);

        Assert.Equal(reviewToken, (await TrackingApi.PublicOkAsync(visitor, token)).GetProperty("reviewToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, reviewToken, 5)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await TrackingApi.PublicOkAsync(visitor, token)).GetProperty("reviewToken").ValueKind);
    }

    [Fact]
    public async Task S27_11_the_balance_shows_the_payment_state_and_the_remaining_amount_and_the_switch_hides_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products, 100m);
        var id = OrdersApi.IdOf(order);
        var paid = await OrdersApi.PayAsync(owner, id, OrdersApi.Etag(order), 40m);
        Assert.True(paid.IsSuccessStatusCode, await paid.Content.ReadAsStringAsync());
        using var visitor = factory.CreateBareClient();
        var token = await TrackingApi.TokenOfAsync(factory, id);

        var payment = (await TrackingApi.PublicOkAsync(visitor, token)).GetProperty("payment");
        Assert.Equal("partial", payment.GetProperty("state").GetString());
        Assert.Equal(60m, payment.GetProperty("remaining").GetDecimal());

        await factory.ExecuteAsync("UPDATE masterdata.settings SET tracking_show_balance = false");
        Assert.Equal(JsonValueKind.Null, (await TrackingApi.PublicOkAsync(visitor, token)).GetProperty("payment").ValueKind);
    }

    [Fact]
    public async Task S27_12_a_revoked_link_is_404_for_the_page_and_the_lookup_and_a_new_link_replaces_the_old_one_and_moves_the_order_etag()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var no = order.GetProperty("no").GetString()!;
        var phone = await factory.ScalarAsync($"SELECT c.phone FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id WHERE o.id = '{id}'");
        var old = await TrackingApi.TokenOfAsync(factory, id);
        using var visitor = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.PreconditionRequired, (await TrackingApi.ActionAsync(owner, id, "revoke", null)).StatusCode);
        var revoked = await TrackingApi.ActionAsync(owner, id, "revoke", OrdersApi.Etag(order));
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.False((await IdentityApi.JsonAsync(revoked)).GetProperty("active").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.PublicAsync(visitor, old)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.LookupAsync(visitor, no, phone)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await TrackingApi.ActionAsync(owner, id, "regenerate", OrdersApi.Etag(order))).StatusCode);

        var current = await OrdersApi.GetAsync(owner, id);
        var regenerated = await TrackingApi.ActionAsync(owner, id, "regenerate", OrdersApi.Etag(current));
        var state = await IdentityApi.JsonAsync(regenerated);
        var fresh = await TrackingApi.TokenOfAsync(factory, id);

        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        Assert.NotEqual(old, fresh);
        Assert.EndsWith("/track/" + fresh, state.GetProperty("url").GetString(), StringComparison.Ordinal);
        Assert.NotEqual(OrdersApi.Etag(current), regenerated.Headers.ETag!.ToString());
        Assert.Equal(OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), regenerated.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.PublicAsync(visitor, old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await TrackingApi.PublicAsync(visitor, fresh)).StatusCode);
        Assert.DoesNotContain(fresh, await factory.ScalarAsync("SELECT coalesce(string_agg(concat_ws(' ', before::text, after::text, details::text), ' '), '') FROM public.audit_log"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task S27_18_the_page_is_private_no_cache_and_noindex_and_answers_304_until_the_stage_changes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var token = await TrackingApi.TokenOfAsync(factory, id);
        using var visitor = factory.CreateBareClient();

        var first = await TrackingApi.PublicAsync(visitor, token);
        var etag = first.Headers.ETag!.ToString();
        Assert.True(first.Headers.CacheControl is { Private: true, NoCache: true, Public: false }, first.Headers.CacheControl?.ToString());
        Assert.Equal("noindex", first.Headers.GetValues("X-Robots-Tag").Single());

        using var again = new HttpRequestMessage(HttpMethod.Get, $"{TrackingApi.PublicTrack}/{token}");
        again.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(etag));
        Assert.Equal(HttpStatusCode.NotModified, (await visitor.SendAsync(again)).StatusCode);

        var moved = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(order), 1);
        Assert.True(moved.IsSuccessStatusCode, await moved.Content.ReadAsStringAsync());
        using var after = new HttpRequestMessage(HttpMethod.Get, $"{TrackingApi.PublicTrack}/{token}");
        after.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(etag));
        var changed = await visitor.SendAsync(after);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(etag, changed.Headers.ETag!.ToString());
    }
}
