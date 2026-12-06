using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>S00.6 (audit) and S00.20 (gap-free numbering).</summary>
[Collection(ApiCollection.Name)]
public sealed class AuditAndNumberingTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S00_6_saving_an_entity_writes_a_data_audit_row_with_before_and_after_without_the_excluded_column()
    {
        var userId = Guid.NewGuid();
        using var client = factory.ClientFor(userId);
        var created = await client.PostAsJsonAsync("/api/v1/probe/items", new { name = "first", secret = "TOP-SECRET" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/probe/items/{id}") { Content = JsonContent.Create(new { name = "second" }) };
        request.Headers.TryAddWithoutValidation("If-Match", created.Headers.ETag!.Tag);
        (await client.SendAsync(request)).EnsureSuccessStatusCode();

        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT action, category, actor_id, entity, before::text, after::text FROM public.audit_log WHERE entity_id = $1 ORDER BY at, id", connection);
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<(string Action, string Category, Guid? Actor, string Entity, string? Before, string? After)>();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5)));
        }

        Assert.Equal(2, rows.Count);
        Assert.Equal("probe-item.insert", rows[0].Action);
        Assert.Equal("data", rows[0].Category);
        Assert.Equal(userId, rows[0].Actor);
        Assert.Equal("test.probe_items", rows[0].Entity);
        Assert.Null(rows[0].Before);
        Assert.Contains("\"name\": \"first\"", rows[0].After, StringComparison.Ordinal);
        Assert.Equal("probe-item.update", rows[1].Action);
        Assert.Contains("\"name\": \"first\"", rows[1].Before, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"second\"", rows[1].After, StringComparison.Ordinal);
        Assert.All(rows, r => Assert.DoesNotContain("TOP-SECRET", (r.Before ?? "") + (r.After ?? ""), StringComparison.Ordinal));
        Assert.All(rows, r => Assert.DoesNotContain("secret", (r.Before ?? "") + (r.After ?? ""), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task S00_20_fifty_parallel_allocations_are_unique_and_consecutive_and_a_rollback_leaves_no_gap()
    {
        using var client = factory.ClientFor(Guid.NewGuid());

        var numbers = await Task.WhenAll(Enumerable.Range(0, 50).Select(async _ =>
        {
            var response = await client.PostAsync("/api/v1/probe/numbers/quote", null);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();
        }));

        Assert.Equal(Enumerable.Range(1, 50).Select(i => (long)i), numbers.Order());

        var rolledBack = await client.PostAsync("/api/v1/probe/numbers/quote?rollback=true", null);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, rolledBack.StatusCode);

        var next = await client.PostAsync("/api/v1/probe/numbers/quote", null);
        Assert.Equal(51, (await next.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64());
    }
}
