using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>S6.11 to S6.13 and S6.21: the list filters and sorts, the counters, "today" in the cache keys, the CSV export and the index of the overdue query.</summary>
[Collection(ApiCollection.Name)]
public sealed class OrderQueryTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    private static JsonElement.ArrayEnumerator Items(JsonElement page) => page.GetProperty("items").EnumerateArray();

    [Fact]
    public async Task S6_11_the_status_filters_are_exclusive_and_the_counters_add_up_to_all()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var overdue = await OrdersApi.ListAsync(owner, "status=overdue");
        var inProgress = await OrdersApi.ListAsync(owner, "status=in-progress");
        var counts = await owner.GetFromJsonAsync<JsonElement>("/api/v1/orders/counts");
        var all = await OrdersApi.ListAsync(owner);

        Assert.Equal(2, overdue.GetProperty("total").GetInt32());
        Assert.All(Items(overdue), o => Assert.Equal("overdue", o.GetProperty("statusKey").GetString()));
        Assert.All(Items(overdue), o => Assert.True(o.GetProperty("lateDays").GetInt32() > 0));
        Assert.All(Items(inProgress), o => Assert.Equal("in-progress", o.GetProperty("statusKey").GetString()));
        Assert.Equal(28, all.GetProperty("total").GetInt32());
        Assert.Equal(28, counts.GetProperty("all").GetInt32());
        Assert.Equal(2, counts.GetProperty("overdue").GetInt32());
        Assert.Equal(11, counts.GetProperty("inProgress").GetInt32());
        Assert.Equal(12, counts.GetProperty("completed").GetInt32());
        var sum = new[] { "pending", "inProgress", "completed", "cancelled", "overdue" }.Sum(k => counts.GetProperty(k).GetInt32());
        Assert.Equal(28, sum);
        var stages = counts.GetProperty("stages").EnumerateArray().Select(s => s.GetInt32()).ToList();
        Assert.Equal(6, stages.Count);
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE status IN ('pending','in-progress')"), stages.Sum());
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE status IN ('pending','in-progress') AND stage = 1"), stages[1]);
    }

    [Fact]
    public async Task S6_11_due_soon_payment_state_text_and_amount_sorts_filter_and_order_correctly()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var soon = await OrdersApi.ListAsync(owner, "dueWithinDays=7&sort=due");
        var partial = await OrdersApi.ListAsync(owner, "pay=partial");
        var gulf = await OrdersApi.ListAsync(owner, "q=" + Uri.EscapeDataString("الخليج"));
        var byNo = await OrdersApi.ListAsync(owner, "q=ord-" + OrdersApi.Today()[..4] + "-00005");
        var bySite = await OrdersApi.ListAsync(owner, "q=" + Uri.EscapeDataString("القرين"));
        var amount = await OrdersApi.ListAsync(owner, "sort=amount");
        var due = await OrdersApi.ListAsync(owner, "sort=due");
        var customer = await OrdersApi.ListAsync(owner, $"customerId={Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1)}");
        var stage = await OrdersApi.ListAsync(owner, "stage=1&active=true");
        var range = await OrdersApi.ListAsync(owner, $"from={OrdersApi.DaysFromToday(-10)}&to={OrdersApi.Today()}");
        var page = await OrdersApi.ListAsync(owner, "page=2&pageSize=10");

        var dueDates = Items(soon).Select(o => o.GetProperty("dueDate").GetString()!).ToList();
        Assert.Equal(dueDates.Order(StringComparer.Ordinal), dueDates);
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE status IN ('pending','in-progress') AND due_date BETWEEN current_date AND current_date + 7"), soon.GetProperty("total").GetInt32());
        Assert.NotEmpty(Items(partial));
        Assert.All(Items(partial), o => Assert.Equal("partial", o.GetProperty("paymentState").GetString()));
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE paid > 0 AND paid < total"), partial.GetProperty("total").GetInt32());
        Assert.NotEmpty(Items(gulf));
        Assert.All(Items(gulf), o => Assert.Contains("الخليج", o.GetProperty("customerName").GetString()));
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders o JOIN crm.customers c ON c.id = o.customer_id WHERE c.name LIKE '%الخليج%'"), gulf.GetProperty("total").GetInt32());
        Assert.Equal(await factory.CountAsync($"SELECT count(*) FROM sales.orders WHERE lower(order_no) = 'ord-{OrdersApi.Today()[..4]}-00005'"), byNo.GetProperty("total").GetInt32());
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM sales.orders WHERE site LIKE '%القرين%'"), bySite.GetProperty("total").GetInt32());
        var totals = Items(amount).Select(o => o.GetProperty("total").GetDecimal()).ToList();
        Assert.Equal(totals.OrderByDescending(t => t), totals);
        Assert.Equal(Items(due).Select(o => o.GetProperty("dueDate").GetString()!).Order(StringComparer.Ordinal), Items(due).Select(o => o.GetProperty("dueDate").GetString()!));
        Assert.All(Items(customer), o => Assert.Equal(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), o.GetProperty("customerId").GetGuid()));
        Assert.All(Items(stage), o => Assert.Equal(1, o.GetProperty("stage").GetInt32()));
        Assert.All(Items(range), o => Assert.InRange(string.CompareOrdinal(o.GetProperty("orderDate").GetString(), OrdersApi.DaysFromToday(-10)), 0, int.MaxValue));
        Assert.Equal(10, page.GetProperty("items").GetArrayLength());
        Assert.Equal(2, page.GetProperty("page").GetInt32());
        foreach (var bad in new[] { "status=done", "sort=name", "pay=late", "stage=9", "dueWithinDays=400", "from=2026-12-31&to=2026-01-01" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"/api/v1/orders?{bad}")).StatusCode);
        }
    }

    [Fact]
    public async Task S6_11_the_list_and_the_counts_need_orders_view()
    {
        var readerId = Guid.CreateVersion7();
        var nobodyId = Guid.CreateVersion7();
        factory.Permissions.Grant(readerId, "orders.view");
        using var reader = factory.ClientFor(readerId);
        using var nobody = factory.ClientFor(nobodyId);
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/v1/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/v1/orders/counts")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync("/api/v1/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/orders/counts")).StatusCode);
    }

    [Fact]
    public async Task S6_12_the_counters_change_when_the_day_changes_with_no_write()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain)], dueDate: OrdersApi.Today()));
        var today = await owner.GetFromJsonAsync<JsonElement>("/api/v1/orders/counts");
        _ = await OrdersApi.ListAsync(owner, "status=overdue");

        await using var tomorrow = OrdersApi.HostAt(factory, DateTimeOffset.UtcNow.AddDays(1));
        using var later = OrdersApi.SameUserOn(factory, owner, tomorrow);
        var next = await later.GetFromJsonAsync<JsonElement>("/api/v1/orders/counts");
        var overdueNext = await OrdersApi.ListAsync(later, "status=overdue");

        Assert.Equal(today.GetProperty("overdue").GetInt32() + 1, next.GetProperty("overdue").GetInt32());
        Assert.Equal(next.GetProperty("overdue").GetInt32(), overdueNext.GetProperty("total").GetInt32());
        Assert.Equal(today.GetProperty("all").GetInt32(), next.GetProperty("all").GetInt32());
    }

    [Fact]
    public async Task S6_13_the_export_is_csv_with_a_byte_order_mark_the_front_end_columns_overdue_escaped_quotes_and_needs_orders_export()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain, 1, 12.5m)], site: "فيلا \"الأمل\""));

        var response = await owner.GetAsync("/api/v1/orders/export?sort=newest");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var overdue = await owner.GetAsync("/api/v1/orders/export?status=overdue");
        var overdueText = System.Text.Encoding.UTF8.GetString(await overdue.Content.ReadAsByteArrayAsync());
        var readerId = Guid.CreateVersion7();
        factory.Permissions.Grant(readerId, "orders.view");
        using var reader = factory.ClientFor(readerId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        Assert.StartsWith("\"id\",\"customer\",\"site\",\"status\",\"stage\",\"created\",\"due\",\"doors\",\"total\",\"paid\",\"remaining\"", text, StringComparison.Ordinal);
        Assert.Contains("\"فيلا \"\"الأمل\"\"\"", text, StringComparison.Ordinal);
        Assert.Contains("\"12.500\",\"0.000\",\"12.500\"", text, StringComparison.Ordinal);
        Assert.Matches(@"orders-\d{4}-\d{2}-\d{2}\.csv", response.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal(3, overdueText.Split("\r\n").Length);
        Assert.Contains("\"overdue\"", overdueText, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync("/api/v1/orders/export")).StatusCode);
    }

    [Fact]
    public async Task S6_21_the_overdue_query_on_100000_orders_uses_the_partial_index_on_status_and_due_date()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customers = string.Join(",", Enumerable.Range(1, 11).Select(n => $"'{Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(n)}'::uuid"));
        await factory.ExecuteAsync($"""
            INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at)
            SELECT gen_random_uuid(), 'ORD-2020-' || lpad(g::text, 6, '0'), (ARRAY[{customers}])[1 + g % 11], 'موقع ' || g,
                   CASE WHEN g % 100 = 0 THEN 'pending' WHEN g % 100 = 1 THEN 'in-progress' ELSE 'completed' END,
                   CASE WHEN g % 100 = 0 THEN 0 WHEN g % 100 = 1 THEN 2 ELSE 5 END,
                   current_date - (g % 700), CASE WHEN g % 100 < 2 THEN GREATEST(current_date + ((g / 100) % 60) - 2, current_date - (g % 700)) ELSE current_date + 10 + (g % 100) END, 100, 0, 1, now(), now()
            FROM generate_series(1, 100000) g;
            """);
        await factory.ExecuteAsync("VACUUM ANALYZE sales.orders");
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["orders"]);

        factory.Sql.Capture = true;
        var found = await OrdersApi.ListAsync(owner, "status=overdue&pageSize=20");
        factory.Sql.Capture = false;
        Assert.InRange(found.GetProperty("total").GetInt32(), 20, 200);

        var sent = factory.Sql.Captured.Where(c => c.Text.Contains("due_date", StringComparison.Ordinal) && c.Text.Contains("sales.orders", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(sent);
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        var plans = new List<string>();
        foreach (var (text, parameters) in sent)
        {
            await using var command = new NpgsqlCommand("EXPLAIN " + text, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            }

            var plan = new List<string>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                plan.Add(reader.GetString(0));
            }

            plans.Add(string.Join('\n', plan));
        }

        var all = string.Join("\n----\n", plans);
        Assert.True(all.Contains("ix_orders_status_due_date", StringComparison.Ordinal), all);
        Assert.DoesNotContain("Seq Scan on orders", all, StringComparison.Ordinal);
    }
}
