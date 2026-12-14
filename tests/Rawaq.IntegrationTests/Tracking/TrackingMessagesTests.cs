using System.Net;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>S27.1, S27.2, S27.6 to S27.9 and S27.16: the tracking token of a new order and the customer messages (link, ready, visit booked, installed, the manual send), each once and switchable.</summary>
[Collection(ApiCollection.Name)]
public sealed class TrackingMessagesTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => TrackingApi.ResetAsync(factory);

    public Task DisposeAsync() => TrackingApi.ResetAsync(factory);

    [Fact]
    public async Task S27_1_a_new_order_and_a_converted_quote_get_a_token_and_the_link_message()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var token = await TrackingApi.TokenOfAsync(factory, id);

        Assert.Matches("^[0-9a-f]{32}$", token);
        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-link"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE dedupe_key = 'track:{id}:created' AND body LIKE '%/track/{token}%' AND body LIKE '%{order.GetProperty("no").GetString()}%'"));

        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");
        var converted = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/convert", SalesApi.Etag(quote));
        Assert.Equal(HttpStatusCode.OK, converted.StatusCode);
        var orderId = (await IdentityApi.JsonAsync(converted)).GetProperty("orderId").GetGuid();
        Assert.Matches("^[0-9a-f]{32}$", await TrackingApi.TokenOfAsync(factory, orderId));
        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, orderId, "tracking-link"));
    }

    [Fact]
    public async Task S27_2_with_the_switch_off_or_a_customer_without_a_usable_phone_the_order_is_made_without_a_message()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        await factory.ExecuteAsync("UPDATE masterdata.settings SET tracking_msg_created = false");
        var off = OrdersApi.IdOf(await OrdersApi.CreateSimpleAsync(owner, products));
        Assert.Equal(0, await TrackingApi.MessagesAsync(factory, off, "tracking-link"));

        await factory.ExecuteAsync("UPDATE masterdata.settings SET tracking_msg_created = true");
        var customer = Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(2);
        var phone = await factory.ScalarAsync($"SELECT phone FROM crm.customers WHERE id = '{customer}'");
        await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '1234567' WHERE id = '{customer}'");
        try
        {
            var response = await OrdersApi.CreateAsync(owner, OrdersApi.Draft(customer, [OrdersApi.Item(products.Plain)]));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var id = OrdersApi.IdOf(await IdentityApi.JsonAsync(response));
            Assert.Equal(0, await TrackingApi.MessagesAsync(factory, id, "tracking-link"));
            Assert.Matches("^[0-9a-f]{32}$", await TrackingApi.TokenOfAsync(factory, id));
        }
        finally
        {
            await factory.ExecuteAsync($"UPDATE crm.customers SET phone = '{phone}' WHERE id = '{customer}'");
        }
    }

    [Fact]
    public async Task S27_6_reaching_ready_queues_one_message_and_a_step_back_and_forward_adds_none()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-ready"));

        foreach (var stage in new[] { 2, 3 })
        {
            var response = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)), stage);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-ready"));
    }

    [Fact]
    public async Task S27_7_a_booked_delivery_shows_as_the_next_visit_and_queues_a_message_and_a_new_day_queues_another_but_a_new_address_does_not()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var day = OperationsApi.WorkDay(2);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, team, day, "pm"));

        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-delivery"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM messaging.outbound_messages WHERE dedupe_key = 'track:{id}:delivery:{day}:pm' AND body LIKE '%{day}%'"));
        using var visitor = factory.CreateBareClient();
        var page = await TrackingApi.PublicOkAsync(visitor, await TrackingApi.TokenOfAsync(factory, id));
        var visit = page.GetProperty("nextVisit");
        Assert.Equal("delivery", visit.GetProperty("kind").GetString());
        Assert.Equal(day, visit.GetProperty("date").GetString());
        Assert.Equal("pm", visit.GetProperty("window").GetString());
        Assert.Equal(await factory.ScalarAsync($"SELECT name FROM operations.teams WHERE id = '{team}'"), visit.GetProperty("teamName").GetString());
        Assert.Equal(["date", "kind", "status", "teamName", "teamNameEn", "window"], visit.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));

        var address = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}", OperationsApi.Etag(job), OperationsApi.JobBody(id, team, day, "pm", address: "عنوان آخر"));
        Assert.True(address.IsSuccessStatusCode, await address.Content.ReadAsStringAsync());
        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-delivery"));

        var moved = await OperationsApi.JobAsync(owner, OperationsApi.IdOf(job));
        var later = OperationsApi.WorkDay(5);
        var reschedule = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}", OperationsApi.Etag(moved), OperationsApi.JobBody(id, team, later, "pm", address: "عنوان آخر"));
        Assert.True(reschedule.IsSuccessStatusCode, await reschedule.Content.ReadAsStringAsync());
        Assert.Equal(2, await TrackingApi.MessagesAsync(factory, id, "tracking-delivery"));
    }

    [Fact]
    public async Task S27_8_with_the_switch_off_a_job_queues_nothing_and_a_cancelled_order_has_no_next_visit()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        await factory.ExecuteAsync("UPDATE masterdata.settings SET tracking_msg_scheduled = false");
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(id, await OperationsApi.TeamAsync(factory, "delivery"), OperationsApi.WorkDay(2)));
        Assert.Equal(0, await TrackingApi.MessagesAsync(factory, id, "tracking-delivery"));

        var cancel = await OrdersApi.CancelAsync(owner, id, OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)));
        Assert.True(cancel.IsSuccessStatusCode, await cancel.Content.ReadAsStringAsync());
        using var visitor = factory.CreateBareClient();
        var page = await TrackingApi.PublicOkAsync(visitor, await TrackingApi.TokenOfAsync(factory, id));
        Assert.Equal("cancelled", page.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("nextVisit").ValueKind);
    }

    [Fact]
    public async Task S27_9_a_done_installation_job_queues_one_installed_message_and_lists_the_door_pages()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _, _) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2, 1);

        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-installation"));
        Assert.Equal(1, await TrackingApi.MessagesAsync(factory, id, "tracking-installed"));
        using var visitor = factory.CreateBareClient();
        var page = await TrackingApi.PublicOkAsync(visitor, await TrackingApi.TokenOfAsync(factory, id));
        Assert.Equal("completed", page.GetProperty("state").GetString());
        var doors = page.GetProperty("doors");
        Assert.Equal(3, doors.GetArrayLength());
        var first = doors[0].GetProperty("token").GetString()!;
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM aftersales.door_units WHERE order_id = '{id}' AND public_token = '{first}'"));
        Assert.Equal("done", TrackingApi.StepStatus(page, 5));
        Assert.Equal(OrdersApi.Today(), TrackingApi.StepOn(page, 5));
    }

    [Fact]
    public async Task S27_16_the_manual_send_queues_the_link_once_a_day_and_is_refused_for_a_switched_off_link_or_a_cancelled_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var id = OrdersApi.IdOf(await OrdersApi.CreateSimpleAsync(owner, products));

        var first = await TrackingApi.SendAsync(owner, id);
        var body = await IdentityApi.JsonAsync(first);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.StartsWith("https://wa.me/", body.GetProperty("waLink").GetString(), StringComparison.Ordinal);
        Assert.False(body.GetProperty("duplicate").GetBoolean());
        var again = await IdentityApi.JsonAsync(await TrackingApi.SendAsync(owner, id));
        Assert.True(again.GetProperty("duplicate").GetBoolean());
        Assert.Equal(body.GetProperty("messageId").GetGuid(), again.GetProperty("messageId").GetGuid());

        var revoke = await TrackingApi.ActionAsync(owner, id, "revoke", OrdersApi.Etag(await OrdersApi.GetAsync(owner, id)));
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        var disabled = await TrackingApi.SendAsync(owner, id);
        Assert.Equal(HttpStatusCode.Conflict, disabled.StatusCode);
        Assert.Equal("Tracking.Disabled", await AftersalesApi.CodeOf(disabled));

        var other = OrdersApi.IdOf(await OrdersApi.CreateSimpleAsync(owner, products));
        await OrdersApi.CancelAsync(owner, other, OrdersApi.Etag(await OrdersApi.GetAsync(owner, other)));
        var cancelled = await TrackingApi.SendAsync(owner, other);
        Assert.Equal(HttpStatusCode.Conflict, cancelled.StatusCode);
        Assert.Equal("Tracking.OrderCancelled", await AftersalesApi.CodeOf(cancelled));
    }
}
