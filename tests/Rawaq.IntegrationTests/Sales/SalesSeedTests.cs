using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>Spec 05 section 6: the development quotes and the counter, and the database constraints of the three tables.</summary>
[Collection(ApiCollection.Name)]
public sealed class SalesSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetSalesAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_two_development_quotes_and_the_counter_match_the_spec()
    {
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        Assert.Equal("contact|new|0.000|0", await factory.ScalarAsync("SELECT source || '|' || status || '|' || total || '|' || door_count FROM sales.quotes WHERE no = 'Q-0001'"));
        Assert.Equal("configurator|contacted|856.000|8", await factory.ScalarAsync("SELECT source || '|' || status || '|' || total || '|' || door_count FROM sales.quotes WHERE no = 'Q-0002'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM sales.quote_lines l JOIN sales.quotes q ON q.id = l.quote_id WHERE q.no = 'Q-0001'"));
        Assert.Equal("100x220|oak|8|89.000|18.000|856.000", await factory.ScalarAsync(
            "SELECT width || 'x' || height || '|' || color || '|' || qty || '|' || unit_price || '|' || accessories_per_door || '|' || line_total FROM sales.quote_lines"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM sales.quote_line_accessories"));
        Assert.Equal(2, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'quote' AND year = 0"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE created_at < now() - interval '2 days'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE eta IS NOT NULL"));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing_while_the_table_is_not_empty()
    {
        await factory.Services.SeedSalesAsync();
        await factory.Services.SeedSalesAsync();

        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        Assert.Equal(2, await factory.CountAsync("SELECT value FROM numbering.counters WHERE scope = 'quote'"));
    }

    [Fact]
    public async Task The_database_refuses_a_bad_status_source_phone_total_duplicate_number_and_a_converted_quote_without_an_order()
    {
        const string insert = "INSERT INTO sales.quotes (id, no, customer_name, phone, source, status, total, door_count, order_id, status_changed_at, created_at) VALUES (gen_random_uuid(), ";

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '+965 9999 9999', 'contact', 'done', 0, 0, NULL, now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '+965 9999 9999', 'fax', 'new', 0, 0, NULL, now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '1234567', 'contact', 'new', 0, 0, NULL, now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '+965 9999 9999', 'contact', 'new', -1, 0, NULL, now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0001', 'x', '+965 9999 9999', 'contact', 'new', 0, 0, NULL, now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '+965 9999 9999', 'contact', 'converted', 0, 0, NULL, now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '+965 9999 9999', 'contact', 'new', 0, 0, gen_random_uuid(), now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'Q-0050', 'x', '+965 9999 9999', 'contact', 'converted', 0, 0, gen_random_uuid(), now(), now())")); // the foreign key to sales.orders

        var order = Guid.NewGuid();
        await SalesApi.InsertBareOrderAsync(factory, order);
        await factory.ExecuteAsync(insert + $"'Q-0050', 'x', '+965 9999 9999', 'contact', 'converted', 0, 0, '{order}', now(), now())");
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + $"'Q-0051', 'x', '+965 9999 9999', 'contact', 'converted', 0, 0, '{order}', now(), now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync($"DELETE FROM sales.orders WHERE id = '{order}'")); // RESTRICT while a quote points at it

        var quoteId = await factory.ScalarAsync("SELECT id FROM sales.quotes WHERE no = 'Q-0002'");
        var lineId = await factory.ScalarAsync($"SELECT id FROM sales.quote_lines WHERE quote_id = '{quoteId}'");
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(
            $"INSERT INTO sales.quote_lines (id, quote_id, line_no, product_id, product_name, product_name_en, door_type, family, color, width, height, qty, unit_price, accessories_per_door, line_total) VALUES (gen_random_uuid(), '{quoteId}', 1, gen_random_uuid(), 'a', 'a', 'PVC', 'plain', 'white', 90, 210, 1, 1, 0, 1)"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(
            $"INSERT INTO sales.quote_lines (id, quote_id, line_no, product_id, product_name, product_name_en, door_type, family, color, width, height, qty, unit_price, accessories_per_door, line_total) VALUES (gen_random_uuid(), '{quoteId}', 2, gen_random_uuid(), 'a', 'a', 'PVC', 'plain', 'white', 90, 210, 501, 1, 0, 1)"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(
            $"INSERT INTO sales.quote_line_accessories (quote_line_id, code, name, name_en, price) VALUES ('{lineId}', 'handle', 'x', 'x', 1)"));
    }
}
