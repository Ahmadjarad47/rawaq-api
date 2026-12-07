using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using static Rawaq.IntegrationTests.Insights.InsightsApi;

namespace Rawaq.IntegrationTests.Insights;

/// <summary>The reports are aggregates in SQL: the number of statements does not grow with the data, and the aging report reads the partial index.</summary>
[Collection(ApiCollection.Name)]
public sealed class InsightsQueryTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    private static readonly string[] Reports = ["dashboard", "revenue/monthly", "profit?period=all", "receivables-aging", "quality", "delivery"];

    private async Task<long[]> StatementsAsync(HttpClient owner)
    {
        var counts = new List<long>();
        foreach (var report in Reports)
        {
            await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["reports", "orders", "inspections", "jobs", "eta"]);
            var before = factory.Sql.Count;
            await GetAsync(owner, $"{Base}/{report}");
            counts.Add(factory.Sql.Count - before);
        }

        return [.. counts];
    }

    private async Task InsertOrdersAsync(int count)
    {
        var customers = string.Join(",", Enumerable.Range(1, 11).Select(n => $"'{CrmSeedCatalog.CustomerId(n)}'::uuid"));
        await factory.ExecuteAsync($"""
            INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at)
            SELECT gen_random_uuid(), 'ORD-2020-' || lpad(g::text, 6, '0'), (ARRAY[{customers}])[1 + g % 11], 'site ' || g,
                   CASE WHEN g % 50 = 0 THEN 'in-progress' WHEN g % 97 = 0 THEN 'cancelled' ELSE 'completed' END,
                   CASE WHEN g % 50 = 0 THEN 1 WHEN g % 97 = 0 THEN 0 ELSE 5 END,
                   current_date - (g % 700), current_date + 10, 100, CASE WHEN g % 50 = 0 THEN 40 ELSE 100 END, 3, now(), now()
            FROM generate_series(1, {count}) g;
            """);
    }

    [Fact]
    public async Task The_number_of_statements_per_report_does_not_depend_on_the_number_of_orders()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await StatementsAsync(owner);
        var small = await StatementsAsync(owner);

        await InsertOrdersAsync(1500);
        var large = await StatementsAsync(owner);

        Assert.Equal(small, large);
        Assert.All(small, n => Assert.InRange(n, 1, 16));
    }

    [Fact]
    public async Task The_aging_report_on_60000_orders_reads_the_receivable_partial_index()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await InsertOrdersAsync(60000);
        await factory.ExecuteAsync("VACUUM ANALYZE sales.orders");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["orders", "reports"]);

        factory.Sql.Capture = true;
        var report = await GetAsync(owner, $"{Base}/receivables-aging");
        factory.Sql.Capture = false;

        Assert.True(report.GetProperty("rows").GetArrayLength() > 0);
        var sent = factory.Sql.Captured.Where(c => c.Text.Contains("sales.orders", StringComparison.Ordinal) && c.Text.Contains("due", StringComparison.Ordinal)).ToList();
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

            await using var reader = await command.ExecuteReaderAsync();
            var plan = new List<string>();
            while (await reader.ReadAsync())
            {
                plan.Add(reader.GetString(0));
            }

            plans.Add(string.Join('\n', plan));
        }

        var all = string.Join("\n----\n", plans);
        Assert.Contains("ix_orders_receivable", all, StringComparison.Ordinal);
        Assert.DoesNotContain("Seq Scan on orders", all, StringComparison.Ordinal);
    }
}
