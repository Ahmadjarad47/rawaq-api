using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Domain.Common;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Crm;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S6.14 to S6.16, S6.19, S6.20 and S6.23: protected deletes, the customer and product usage, the stage service in a transaction, the database checks and the payment permission.</summary>
[Collection(ApiCollection.Name)]
public sealed class OrderIntegrityTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    [Fact]
    public async Task S6_14_an_order_with_a_payment_cannot_be_deleted_and_one_from_a_quote_resets_the_quote_in_the_same_transaction()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "quotes.view");
        using var viewer = factory.ClientFor(viewerId);
        var products = await OrdersApi.ProductsAsync(owner);
        var paid = await OrdersApi.CreateSimpleAsync(owner, products);
        var payment = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(paid), OrdersApi.Etag(paid), 10m);

        var refused = await OrdersApi.DeleteAsync(owner, OrdersApi.IdOf(paid), OrdersApi.EtagOf(payment));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Order.HasPayments", await IdentityApi.CodeAsync(refused));

        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var quoteId = Guid.CreateVersion7();
        await factory.ExecuteAsync($"""
            INSERT INTO sales.quotes (id, no, customer_name, phone, source, status, total, door_count, order_id, status_changed_at, created_at)
            VALUES ('{quoteId}', 'Q-0099', 'محوّل', '+965 9999 9999', 'contact', 'converted', 0, 0, '{id}', now(), now());
            """);
        var detail = await OrdersApi.GetAsync(owner, id);
        await using var stream = await SseClient.ConnectAsync(viewer);
        await factory.DrainOutboxAsync();

        var deleted = await OrdersApi.DeleteAsync(owner, id, OrdersApi.Etag(detail));
        await factory.DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal("contacted|", await factory.ScalarAsync($"SELECT status || '|' || coalesce(order_id::text, '') FROM sales.quotes WHERE id = '{quoteId}'"));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM sales.order_items WHERE order_id = '{id}'"));
        var change = await stream.NextOfTypeAsync("change");
        Assert.Equal("quotes", change.Json.GetProperty("topic").GetString());
        Assert.Equal("updated", change.Json.GetProperty("action").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/orders/{id}")).StatusCode);
    }

    [Fact]
    public async Task S6_14_the_delete_needs_the_current_etag_and_orders_delete()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var salesUser = await factory.SignedInClientAsync("noura@rawaq.example");
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);

        var none = await OrdersApi.DeleteAsync(owner, OrdersApi.IdOf(order), null);
        var forbidden = await OrdersApi.DeleteAsync(salesUser, OrdersApi.IdOf(order), OrdersApi.Etag(order));
        var stale = await OrdersApi.DeleteAsync(owner, OrdersApi.IdOf(order), "\"1\"");
        var ok = await OrdersApi.DeleteAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order));

        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
    }

    [Fact]
    public async Task S6_15_a_customer_with_only_a_cancelled_order_is_409_in_use_and_the_cancelled_money_is_left_out_of_the_statistics()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var customer = await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("عميل بطلب ملغي"));
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(CrmApi.IdOf(customer), [OrdersApi.Item(products.Plain, 1, 70m)]));
        await OrdersApi.CancelAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order));

        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/customers/{CrmApi.IdOf(customer)}", CrmApi.Etag(customer));
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
        var stats = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/customers/{CrmApi.IdOf(customer)}/stats");

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Customer.InUse", problem.GetProperty("code").GetString());
        Assert.Equal("orders", problem.GetProperty("usage")[0].GetProperty("source").GetString());
        Assert.Equal(1, problem.GetProperty("usage")[0].GetProperty("n").GetInt32());
        Assert.Equal(1, stats.GetProperty("orders").GetInt32());
        Assert.Equal(0m, stats.GetProperty("total").GetDecimal());
        Assert.Equal(0m, stats.GetProperty("paid").GetDecimal());
    }

    [Fact]
    public async Task S6_16_the_stage_service_in_a_failing_transaction_leaves_nothing_behind_and_a_cancelled_order_is_an_error_for_the_caller()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        await factory.DrainOutboxAsync();
        var events = await factory.CountAsync("SELECT count(*) FROM outbox.messages");
        var lines = await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stage'");

        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var stages = scope.ServiceProvider.GetRequiredService<IOrderStageService>();
            var failed = await unitOfWork.InTransactionAsync(async token =>
            {
                var moved = await stages.MoveAsync(id, 2, token);
                Assert.True(moved.IsSuccess);
                Assert.Equal((0, 2), (moved.Value.FromStage, moved.Value.ToStage));
                await unitOfWork.SaveChangesAsync(token);
                return Result.Failure(Error.Failure("Test.AfterMove", "fails after the move"));
            });
            Assert.True(failed.IsFailure);
        }

        await factory.DrainOutboxAsync();
        Assert.Equal(0, await factory.CountAsync($"SELECT stage FROM sales.orders WHERE id = '{id}'"));
        Assert.Equal(lines, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stage'"));
        Assert.Equal(events, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));

        using (var scope = factory.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var stages = scope.ServiceProvider.GetRequiredService<IOrderStageService>();
            var committed = await unitOfWork.InTransactionAsync(async token =>
            {
                var moved = await stages.MoveAsync(id, 3, token);
                await unitOfWork.SaveChangesAsync(token);
                return moved.IsSuccess ? Result.Success() : Result.Failure(moved.Error);
            });
            Assert.True(committed.IsSuccess);
        }

        Assert.Equal("in-progress|3", await factory.ScalarAsync($"SELECT status || '|' || stage FROM sales.orders WHERE id = '{id}'"));
        Assert.Equal(lines + 1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'stage'"));

        await factory.ExecuteAsync($"UPDATE sales.orders SET status = 'cancelled' WHERE id = '{id}'");
        using var cancelledScope = factory.Services.CreateScope();
        var cancelledUnit = cancelledScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var cancelledStages = cancelledScope.ServiceProvider.GetRequiredService<IOrderStageService>();
        string? code = null;
        await cancelledUnit.InTransactionAsync(async token =>
        {
            var moved = await cancelledStages.MoveAsync(id, 4, token);
            code = moved.IsFailure ? moved.Error.Code : null;
            return Result.Success();
        });
        Assert.Equal("Order.Cancelled", code);
    }

    [Fact]
    public async Task S6_19_the_database_refuses_an_inconsistent_status_a_paid_above_total_and_the_other_bad_rows()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var itemId = order.GetProperty("items")[0].GetProperty("id").GetGuid();

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET status = 'pending', stage = 3 WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET status = 'completed', stage = 3 WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET status = 'in-progress', stage = 5 WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET paid = total + 1 WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET stage = 6 WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET due_date = order_date - 1 WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET status = 'done' WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.orders SET order_no = (SELECT order_no FROM sales.orders WHERE id <> '{id}' LIMIT 1) WHERE id = '{id}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.order_items SET qty = 0 WHERE id = '{itemId}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.order_items SET color = 'no-such-colour' WHERE id = '{itemId}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"UPDATE sales.order_items SET color_kind = 'accessory' WHERE id = '{itemId}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO sales.order_payments (id, order_id, amount, paid_on, method, created_at) VALUES (gen_random_uuid(), '{id}', 0, current_date, 'cash', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"INSERT INTO sales.order_payments (id, order_id, amount, paid_on, method, created_at) VALUES (gen_random_uuid(), '{id}', 1, current_date, 'visa', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM crm.customers WHERE id = '{order.GetProperty("customerId").GetGuid()}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM catalog.products WHERE id = '{products.Plain}'"));
        Assert.Equal("100.000|100.000", await factory.ScalarAsync($"SELECT due || '|' || (SELECT line_total FROM sales.order_items WHERE id = '{itemId}') FROM sales.orders WHERE id = '{id}'"));
    }

    [Fact]
    public async Task S6_20_a_product_and_a_colour_that_order_lines_use_are_409_with_the_orders_in_the_usage()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        await OrdersApi.CreateSimpleAsync(owner, products, color: "beige");
        var product = await Catalog.CatalogApi.ProductAsync(owner, "pvc-plain-door");

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{Catalog.CatalogApi.IdOf(product)}", Catalog.CatalogApi.Etag(product));
        var problem = await delete.Content.ReadFromJsonAsync<JsonElement>();
        var beige = await MasterDataApi.LookupAsync(owner, "door-color", "beige");
        var colour = await MasterDataApi.DeleteLookupAsync(owner, beige);
        var colourProblem = await colour.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Product.InUse", problem.GetProperty("code").GetString());
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "orders" && u.GetProperty("n").GetInt32() >= 1);
        Assert.Equal(HttpStatusCode.Conflict, colour.StatusCode);
        Assert.Equal("Lookup.InUse", colourProblem.GetProperty("code").GetString());
        var ordersUsage = colourProblem.GetProperty("usage").EnumerateArray().Single(u => u.GetProperty("source").GetString() == "orders");
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.order_items WHERE color = 'beige'"), ordersUsage.GetProperty("n").GetInt32());
    }

    [Fact]
    public async Task S6_23_payments_need_accounting_create_and_the_accountant_has_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        var editorId = Guid.CreateVersion7();
        factory.Permissions.Grant(editorId, "orders.edit");
        factory.Permissions.Grant(editorId, "orders.view");
        using var editor = factory.ClientFor(editorId);
        using var accountant = await factory.SignedInClientAsync("mariam@rawaq.example");

        var denied = await OrdersApi.PayAsync(editor, id, OrdersApi.Etag(order), 10m);
        var allowed = await OrdersApi.PayAsync(accountant, id, OrdersApi.Etag(order), 10m);
        var paymentId = (await allowed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("payments")[0].GetProperty("id").GetGuid();
        var deniedDelete = await OrdersApi.DeletePaymentAsync(editor, id, paymentId, OrdersApi.EtagOf(allowed));
        var stageByEditor = await OrdersApi.StageAsync(editor, id, OrdersApi.EtagOf(allowed), 1);

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stageByEditor.StatusCode);
    }

    [Fact]
    public async Task The_development_orders_match_the_spec_and_the_counter_follows_the_highest_number()
    {
        Assert.Equal(28, await factory.CountAsync("SELECT count(*) FROM sales.orders"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE status IN ('pending','in-progress') AND due_date < current_date"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE status = 'pending'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.orders o JOIN crm.customers c ON c.id = o.customer_id WHERE c.status <> 'active'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE paid > total"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM (SELECT o.id FROM sales.orders o LEFT JOIN sales.order_items i ON i.order_id = o.id GROUP BY o.id, o.total, o.door_count HAVING coalesce(sum(i.line_total), 0) <> o.total OR coalesce(sum(i.qty), 0) <> o.door_count) x"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.orders o WHERE paid <> coalesce((SELECT sum(amount) FROM sales.order_payments p WHERE p.order_id = o.id), 0)"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.order_payments WHERE paid_on > current_date + 1"));
        var year = OrdersApi.Today()[..4];
        Assert.Equal(
            await factory.CountAsync($"SELECT max(substring(order_no from 10)::int) FROM sales.orders WHERE order_no LIKE 'ORD-{year}-%'"),
            await factory.CountAsync($"SELECT value FROM numbering.counters WHERE scope = 'order' AND year = {year}"));

        await factory.Services.SeedOrdersAsync();
        Assert.Equal(28, await factory.CountAsync("SELECT count(*) FROM sales.orders"));
    }
}
