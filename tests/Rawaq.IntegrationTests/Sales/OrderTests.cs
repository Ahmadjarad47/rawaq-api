using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S6.1 to S6.10, S6.17 and S6.18: creating, validating, the stage machine, cancel and re-open, payments, edits, concurrency and the cache.</summary>
[Collection(ApiCollection.Name)]
public sealed class OrderTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetCrmAsync();

    private static string Year() => OrdersApi.Today()[..4];

    [Fact]
    public async Task S6_1_a_valid_order_is_201_pending_numbered_from_the_counter_with_an_activity_line_and_an_event()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "orders.view");
        using var viewer = factory.ClientFor(viewerId);
        await using var stream = await SseClient.ConnectAsync(viewer);
        var products = await OrdersApi.ProductsAsync(owner);
        var before = await factory.CountAsync($"SELECT value FROM numbering.counters WHERE scope = 'order' AND year = {Year()}");

        var response = await OrdersApi.CreateAsync(owner, OrdersApi.Draft(CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain, 3, 60.5m), OrdersApi.Item(products.Modern, 1, 100m, "black")]));
        var order = await response.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"ORD-{Year()}-{before + 1:D5}", order.GetProperty("no").GetString());
        Assert.Equal($"/api/v1/orders/{OrdersApi.IdOf(order)}", response.Headers.Location!.ToString());
        Assert.Equal(OrdersApi.Etag(order), response.Headers.ETag!.ToString());
        Assert.Equal("pending", order.GetProperty("status").GetString());
        Assert.Equal("pending", order.GetProperty("statusKey").GetString());
        Assert.Equal(0, order.GetProperty("stage").GetInt32());
        Assert.Equal("measure", order.GetProperty("stageKey").GetString());
        Assert.Equal(OrdersApi.Today(), order.GetProperty("orderDate").GetString());
        Assert.Equal(281.5m, order.GetProperty("total").GetDecimal());
        Assert.Equal(281.5m, order.GetProperty("due").GetDecimal());
        Assert.Equal(4, order.GetProperty("doorCount").GetInt32());
        Assert.Equal("unpaid", order.GetProperty("paymentState").GetString());
        Assert.Equal(2, order.GetProperty("items").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, order.GetProperty("quote").ValueKind);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'order' AND topic = 'orders' AND text LIKE '%{order.GetProperty("no").GetString()}%'"));
        var change = await stream.NextOfTypeAsync("change");
        Assert.Equal("orders", change.Json.GetProperty("topic").GetString());
        Assert.Equal("created", change.Json.GetProperty("action").GetString());
    }

    [Fact]
    public async Task S6_2_an_empty_draft_is_400_with_an_arabic_error_per_field_and_a_fractional_quantity_is_a_field_error()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var empty = await OrdersApi.CreateAsync(owner, new { customerId = Guid.Empty, site = "  ", items = Array.Empty<object>() });
        var problem = await empty.Content.ReadFromJsonAsync<JsonElement>();
        var fraction = await OrdersApi.CreateAsync(owner, OrdersApi.Draft(CrmSeedCatalog.CustomerId(1), [new Dictionary<string, object?> { ["productId"] = products.Plain, ["qty"] = 1.5, ["unitPrice"] = 10 }]));
        var fractionErrors = (await fraction.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var errors = problem.GetProperty("errors");
        Assert.Contains("العميل", errors.GetProperty("customerId")[0].GetString());
        Assert.Contains("الموقع", errors.GetProperty("site")[0].GetString());
        Assert.Contains("بنداً", errors.GetProperty("items")[0].GetString());
        Assert.Contains("تاريخ التسليم", errors.GetProperty("dueDate")[0].GetString());
        Assert.Equal(HttpStatusCode.BadRequest, fraction.StatusCode);
        Assert.Contains("عدد صحيح", fractionErrors.GetProperty("items[0].qty")[0].GetString());
    }

    [Fact]
    public async Task S6_3_an_inactive_customer_cannot_get_a_new_order_but_an_old_order_keeps_its_customer_when_it_is_switched_off()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products, customer: 2);

        var inactive = await OrdersApi.CreateAsync(owner, OrdersApi.Draft(CrmSeedCatalog.CustomerId(12), [OrdersApi.Item(products.Plain)]));
        var customer = await Crm.CrmApi.CustomerByNameAsync(owner, "مجموعة الدار العقارية");
        Assert.Equal(HttpStatusCode.OK, (await Crm.CrmApi.UpdateCustomerAsync(owner, customer, ("status", "inactive"))).StatusCode);
        var unchanged = await OrdersApi.UpdateAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), OrdersApi.BodyOf(order, site: "موقع آخر"));
        var moved = await OrdersApi.UpdateAsync(owner, OrdersApi.IdOf(order), OrdersApi.EtagOf(unchanged), OrdersApi.BodyOf(order, customerId: CrmSeedCatalog.CustomerId(12)));
        var unknown = await OrdersApi.CreateAsync(owner, OrdersApi.Draft(Guid.NewGuid(), [OrdersApi.Item(products.Plain)]));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
        Assert.Equal("Order.CustomerInactive", await IdentityApi.CodeAsync(inactive));
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, moved.StatusCode);
        Assert.Equal("Order.CustomerNotFound", await IdentityApi.CodeAsync(unknown));
    }

    [Fact]
    public async Task S6_4_twenty_parallel_creates_get_twenty_consecutive_numbers_and_a_new_year_restarts_at_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var before = await factory.CountAsync($"SELECT value FROM numbering.counters WHERE scope = 'order' AND year = {Year()}");

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => OrdersApi.CreateAsync(owner, OrdersApi.Draft(CrmSeedCatalog.CustomerId(1 + (i % 5)), [OrdersApi.Item(products.Plain)]))));
        var numbers = new List<string>();
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            numbers.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("no").GetString()!);
        }

        Assert.Equal(20, numbers.Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 20).Select(i => $"ORD-{Year()}-{before + i:D5}").Order(), numbers.Order());

        // 2027-01-01 12:00 Kuwait: the order date is that day, so the number is the first of 2027.
        await owner.GetAsync("/api/v1/orders/counts");
        await using var host = OrdersApi.HostAt(factory, new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero));
        using var later = OrdersApi.SameUserOn(factory, owner, host);
        var created = await OrdersApi.CreateOkAsync(later, OrdersApi.Draft(CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain)], dueDate: "2027-01-15"));

        Assert.Equal("ORD-2027-00001", created.GetProperty("no").GetString());
        Assert.Equal("2027-01-01", created.GetProperty("orderDate").GetString());
    }

    [Fact]
    public async Task S6_5_the_stage_machine_moves_the_status_like_the_front_end()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var etag = OrdersApi.Etag(order);

        async Task<JsonElement> Move(int stage)
        {
            var response = await OrdersApi.StageAsync(owner, id, etag, stage);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            etag = OrdersApi.EtagOf(response);
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        var two = await Move(2);
        Assert.Equal(("in-progress", 2), (two.GetProperty("status").GetString(), two.GetProperty("stage").GetInt32()));
        await Move(4);
        var five = await Move(5);
        Assert.Equal("completed", five.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, five.GetProperty("completedAt").ValueKind);
        var zero = await Move(0);
        Assert.Equal(("pending", 0, JsonValueKind.Null), (zero.GetProperty("status").GetString(), zero.GetProperty("stage").GetInt32(), zero.GetProperty("completedAt").ValueKind));
        await Move(5);
        var three = await Move(3);
        Assert.Equal(("in-progress", 3), (three.GetProperty("status").GetString(), three.GetProperty("stage").GetInt32()));
        var backToZero = await Move(0);
        Assert.Equal(("in-progress", 0), (backToZero.GetProperty("status").GetString(), backToZero.GetProperty("stage").GetInt32()));

        // The same stage: 200, the same version, no event and no activity line.
        await factory.DrainOutboxAsync();
        var events = await factory.CountAsync($"SELECT count(*) FROM outbox.messages WHERE payload->>'topic' = 'orders' AND payload->>'id' = '{id}'");
        var lines = await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stage'");
        var same = await OrdersApi.StageAsync(owner, id, etag, 0);
        await factory.DrainOutboxAsync();
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(etag, OrdersApi.EtagOf(same));
        Assert.Equal(events, await factory.CountAsync($"SELECT count(*) FROM outbox.messages WHERE payload->>'topic' = 'orders' AND payload->>'id' = '{id}'"));
        Assert.Equal(lines, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stage'"));

        var cancelled = await OrdersApi.CancelAsync(owner, id, etag);
        var onCancelled = await OrdersApi.StageAsync(owner, id, OrdersApi.EtagOf(cancelled), 2);
        var wrong = await OrdersApi.StageAsync(owner, id, OrdersApi.EtagOf(cancelled), 9);
        Assert.Equal(HttpStatusCode.Conflict, onCancelled.StatusCode);
        Assert.Equal("Order.Cancelled", await IdentityApi.CodeAsync(onCancelled));
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Fact]
    public async Task S6_6_cancel_keeps_the_stage_and_reopen_gives_the_status_of_the_stage()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var step = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(order), 3);

        var cancelled = await OrdersApi.CancelAsync(owner, id, OrdersApi.EtagOf(step));
        var body = await cancelled.Content.ReadFromJsonAsync<JsonElement>();
        var twice = await OrdersApi.CancelAsync(owner, id, OrdersApi.EtagOf(cancelled));
        var reopened = await OrdersApi.ReopenAsync(owner, id, OrdersApi.EtagOf(cancelled));
        var reopenedBody = await reopened.Content.ReadFromJsonAsync<JsonElement>();
        var notCancelled = await OrdersApi.ReopenAsync(owner, id, OrdersApi.EtagOf(reopened));

        Assert.Equal(("cancelled", 3), (body.GetProperty("status").GetString(), body.GetProperty("stage").GetInt32()));
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("cancelledAt").ValueKind);
        Assert.Equal("Order.AlreadyCancelled", await IdentityApi.CodeAsync(twice));
        Assert.Equal(("in-progress", 3), (reopenedBody.GetProperty("status").GetString(), reopenedBody.GetProperty("stage").GetInt32()));
        Assert.Equal("Order.NotCancelled", await IdentityApi.CodeAsync(notCancelled));

        var five = await OrdersApi.CreateSimpleAsync(owner, products);
        var fiveStage = await OrdersApi.StageAsync(owner, OrdersApi.IdOf(five), OrdersApi.Etag(five), 5);
        var fiveCancelled = await OrdersApi.CancelAsync(owner, OrdersApi.IdOf(five), OrdersApi.EtagOf(fiveStage));
        var fiveReopened = await OrdersApi.ReopenAsync(owner, OrdersApi.IdOf(five), OrdersApi.EtagOf(fiveCancelled));
        Assert.Equal("completed", (await fiveReopened.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        var zero = await OrdersApi.CreateSimpleAsync(owner, products);
        var zeroCancelled = await OrdersApi.CancelAsync(owner, OrdersApi.IdOf(zero), OrdersApi.Etag(zero));
        var zeroReopened = await OrdersApi.ReopenAsync(owner, OrdersApi.IdOf(zero), OrdersApi.EtagOf(zeroCancelled));
        Assert.Equal("pending", (await zeroReopened.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.True(await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'order' AND text LIKE 'تم إلغاء%'") >= 3);
    }

    [Fact]
    public async Task S6_7_a_payment_is_rounded_cannot_exceed_the_remaining_amount_and_has_a_date_and_a_state()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);

        var exact = await OrdersApi.CreateSimpleAsync(owner, products);
        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(exact), OrdersApi.Etag(exact), 100.0004m);
        var paidBody = await paid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        Assert.Equal(100m, paidBody.GetProperty("payments")[0].GetProperty("amount").GetDecimal());
        Assert.Equal("paid", paidBody.GetProperty("paymentState").GetString());
        Assert.Equal(OrdersApi.Etag(paidBody), OrdersApi.EtagOf(paid));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'payment' AND text LIKE '%100.000 د.ك%'"));

        var over = await OrdersApi.CreateSimpleAsync(owner, products);
        var exceeds = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(over), OrdersApi.Etag(over), 100.001m);
        var exceedsProblem = await exceeds.Content.ReadFromJsonAsync<JsonElement>();
        var zero = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(over), OrdersApi.Etag(over), 0);
        var future = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(over), OrdersApi.Etag(over), 10m, OrdersApi.DaysFromToday(1));
        var badMethod = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(over), OrdersApi.Etag(over), 10m, method: "visa");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, exceeds.StatusCode);
        Assert.Equal("Order.PaymentExceedsDue", exceedsProblem.GetProperty("code").GetString());
        Assert.Contains("100.000", exceedsProblem.GetProperty("detail").GetString());
        Assert.Equal(100m, exceedsProblem.GetProperty("max").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, future.StatusCode);
        Assert.Equal("Order.PaymentInFuture", await IdentityApi.CodeAsync(future));
        Assert.Equal(HttpStatusCode.BadRequest, badMethod.StatusCode);

        var cancelled = await OrdersApi.CancelAsync(owner, OrdersApi.IdOf(over), OrdersApi.Etag(over));
        var onCancelled = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(over), OrdersApi.EtagOf(cancelled), 10m);
        Assert.Equal(HttpStatusCode.Conflict, onCancelled.StatusCode);
        Assert.Equal("Order.PaymentOnCancelled", await IdentityApi.CodeAsync(onCancelled));

        var partial = await OrdersApi.CreateSimpleAsync(owner, products);
        var half = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(partial), OrdersApi.Etag(partial), 40m, method: "knet", note: "عربون");
        Assert.Equal("partial", (await half.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paymentState").GetString());
    }

    [Fact]
    public async Task S6_8_deleting_a_payment_gives_paid_back_changes_the_etag_and_works_on_a_cancelled_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "orders.view");
        using var viewer = factory.ClientFor(viewerId);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var first = await OrdersApi.PayAsync(owner, id, OrdersApi.Etag(order), 40m);
        var second = await OrdersApi.PayAsync(owner, id, OrdersApi.EtagOf(first), 30m);
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        var firstPayment = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("payments")[0].GetProperty("id").GetGuid();
        var secondPayment = secondBody.GetProperty("payments").EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).Single(p => p != firstPayment);
        await factory.DrainOutboxAsync();
        await using var stream = await SseClient.ConnectAsync(viewer);

        var removed = await OrdersApi.DeletePaymentAsync(owner, id, firstPayment, OrdersApi.EtagOf(second));
        var removedBody = await removed.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();
        var change = await stream.NextOfTypeAsync("change");
        var cancelled = await OrdersApi.CancelAsync(owner, id, OrdersApi.EtagOf(removed));
        var onCancelled = await OrdersApi.DeletePaymentAsync(owner, id, secondPayment, OrdersApi.EtagOf(cancelled));
        var missing = await OrdersApi.DeletePaymentAsync(owner, id, Guid.NewGuid(), OrdersApi.EtagOf(onCancelled));

        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(30m, removedBody.GetProperty("paid").GetDecimal());
        Assert.NotEqual(OrdersApi.EtagOf(second), OrdersApi.EtagOf(removed));
        Assert.Equal("updated", change.Json.GetProperty("action").GetString());
        Assert.Equal(HttpStatusCode.OK, onCancelled.StatusCode);
        Assert.Equal(0m, (await onCancelled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paid").GetDecimal());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("Order.PaymentNotFound", await IdentityApi.CodeAsync(missing));
    }

    [Fact]
    public async Task S6_9_an_edit_cannot_drop_the_total_under_paid_use_a_foreign_line_or_touch_a_cancelled_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var paid = await OrdersApi.PayAsync(owner, id, OrdersApi.Etag(order), 60m);
        var current = await paid.Content.ReadFromJsonAsync<JsonElement>();
        var etag = OrdersApi.EtagOf(paid);

        var below = await OrdersApi.UpdateAsync(owner, id, etag, OrdersApi.BodyOf(current, lines => { lines[0]["unitPrice"] = 59.999m; return lines; }));
        var foreign = await OrdersApi.UpdateAsync(owner, id, etag, OrdersApi.BodyOf(current, lines => { lines[0]["id"] = Guid.NewGuid(); return lines; }));
        var ok = await OrdersApi.UpdateAsync(owner, id, etag, OrdersApi.BodyOf(current, lines => { lines[0]["unitPrice"] = 80m; lines.Add(OrdersApi.Item(products.Modern, 2, 10m, "black")); return lines; }));
        var okBody = await ok.Content.ReadFromJsonAsync<JsonElement>();
        var cancelled = await OrdersApi.CancelAsync(owner, id, OrdersApi.EtagOf(ok));
        var onCancelled = await OrdersApi.UpdateAsync(owner, id, OrdersApi.EtagOf(cancelled), OrdersApi.BodyOf(okBody));

        Assert.Equal("Order.TotalBelowPaid", await IdentityApi.CodeAsync(below));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, below.StatusCode);
        Assert.Equal("Order.ItemNotFound", await IdentityApi.CodeAsync(foreign));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(100m, okBody.GetProperty("total").GetDecimal());
        Assert.Equal(60m, okBody.GetProperty("paid").GetDecimal());
        Assert.Equal(3, okBody.GetProperty("doorCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, onCancelled.StatusCode);
        Assert.Equal("Order.Cancelled", await IdentityApi.CodeAsync(onCancelled));
    }

    [Fact]
    public async Task S6_10_changing_only_the_colour_of_a_line_changes_the_etag_and_gives_one_updated_event_for_the_root()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products, color: "white");
        var id = OrdersApi.IdOf(order);
        await factory.DrainOutboxAsync();
        var before = await factory.CountAsync($"SELECT count(*) FROM outbox.messages WHERE payload->>'topic' = 'orders' AND payload->>'action' = 'updated' AND payload->>'id' = '{id}'");

        var changed = await OrdersApi.UpdateAsync(owner, id, OrdersApi.Etag(order), OrdersApi.BodyOf(order, lines => { lines[0]["color"] = "beige"; return lines; }));
        var body = await changed.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();
        var notOffered = await OrdersApi.UpdateAsync(owner, id, OrdersApi.EtagOf(changed), OrdersApi.BodyOf(body, lines => { lines[0]["color"] = "walnut"; return lines; }));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(OrdersApi.Etag(order), OrdersApi.EtagOf(changed));
        Assert.Equal("beige", body.GetProperty("items")[0].GetProperty("color").GetString());
        Assert.Equal(before + 1, await factory.CountAsync($"SELECT count(*) FROM outbox.messages WHERE payload->>'topic' = 'orders' AND payload->>'action' = 'updated' AND payload->>'id' = '{id}'"));
        Assert.Equal("Order.ColorNotOffered", await IdentityApi.CodeAsync(notOffered));
    }

    [Fact]
    public async Task S6_17_a_stage_change_without_if_match_is_428_and_with_a_stale_etag_412()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);

        var none = await OrdersApi.StageAsync(owner, id, null, 1);
        var first = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(order), 1);
        var stale = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(order), 2);
        var malformed = await OrdersApi.StageAsync(owner, id, "abc", 2);
        var unknown = await OrdersApi.StageAsync(owner, Guid.NewGuid(), "\"1\"", 2);

        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task S6_18_the_cached_order_and_the_customer_list_show_a_new_payment_at_once()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products, 100m, customer: 1);
        var id = OrdersApi.IdOf(order);
        var paidBefore = (await Crm.CrmApi.CustomerByNameAsync(owner, "شركة الخليج للمقاولات")).GetProperty("paid").GetDecimal();
        Assert.Equal(0m, (await OrdersApi.GetAsync(owner, id)).GetProperty("paid").GetDecimal());

        var paid = await OrdersApi.PayAsync(owner, id, OrdersApi.Etag(order), 25m);

        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        Assert.Equal(25m, (await OrdersApi.GetAsync(owner, id)).GetProperty("paid").GetDecimal());
        Assert.Equal(paidBefore + 25m, (await Crm.CrmApi.CustomerByNameAsync(owner, "شركة الخليج للمقاولات")).GetProperty("paid").GetDecimal());
    }
}
