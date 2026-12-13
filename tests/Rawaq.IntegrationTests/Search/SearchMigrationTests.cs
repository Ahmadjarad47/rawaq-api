using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Rawaq.Domain.Common;
using Rawaq.IntegrationTests.Crm;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Search;

/// <summary>The Search migration (spec 14 section 2) and the plans of the statements the search really sends (S14.13, S14.14).</summary>
[Collection(ApiCollection.Name)]
public sealed class SearchMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SearchApi.ResetAsync(factory);

    public Task DisposeAsync() => SearchApi.ResetAsync(factory);

    [Fact]
    public async Task S14_13_the_indexes_exist_and_the_generated_names_lose_their_tashkeel()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customer = await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("مُحَمَّد الزَّعابـي", phone: "+965 6612 9999"));

        var indexes = await factory.ScalarAsync(
            """
            SELECT string_agg(indexname, ',' ORDER BY indexname) FROM pg_indexes
            WHERE indexname IN ('ix_quotes_no_trgm', 'ix_quotes_name_trgm', 'ix_quotes_phone_trgm', 'ix_customers_email_trgm', 'ix_door_units_code_prefix', 'ix_service_tickets_search_trgm')
            """);
        var stored = await factory.ScalarAsync($"SELECT name_search FROM crm.customers WHERE id = '{CrmApi.IdOf(customer)}'");
        var database = await factory.ScalarAsync($"SELECT {ArabicSearch.SqlTranslate("'أَحْمَد آل إبراهيم'")}");

        Assert.Equal("ix_customers_email_trgm,ix_door_units_code_prefix,ix_quotes_name_trgm,ix_quotes_no_trgm,ix_quotes_phone_trgm,ix_service_tickets_search_trgm", indexes);
        Assert.Equal("محمد الزعابي", stored);
        Assert.Equal(ArabicSearch.Normalize("أَحْمَد آل إبراهيم"), database);
    }

    [Theory]
    [InlineData(SearchApi.Word, "c.status AS status", "ix_customers_name_search", "ix_customers_email_trgm")]
    [InlineData("66123478", "c.status AS status", "ix_customers_phone_digits", "ix_customers_name_search")]
    [InlineData(SearchApi.Word, "FROM sales.quotes q", "ix_quotes_no_trgm", "ix_quotes_name_trgm")]
    [InlineData("66991122", "FROM sales.quotes q", "ix_quotes_phone_trgm", "ix_quotes_name_trgm")]
    [InlineData(SearchApi.Word, "WITH by_no AS", "ix_orders_search_trgm", "ix_customers_name_search")]
    [InlineData("ord-2026", "FROM aftersales.door_units u", "ix_door_units_code_prefix", "ix_door_units_code_prefix")]
    [InlineData(SearchApi.Word, "FROM aftersales.service_tickets t", "ix_service_tickets_search_trgm", "ix_service_tickets_search_trgm")]
    public async Task S14_14_the_statements_the_search_sends_can_use_the_trigram_indexes(string q, string marker, string index, string otherIndex)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SearchApi.SeedAsync(factory, owner);

        factory.Sql.Captured.Clear();
        factory.Sql.Capture = true;
        var response = await SearchApi.GetAsync(owner, q, "&limit=10");
        factory.Sql.Capture = false;
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        _ = await response.Content.ReadFromJsonAsync<JsonElement>();

        var (text, parameters) = Assert.Single(factory.Sql.Captured, c => c.Text.Contains(marker, StringComparison.Ordinal));
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        // The test tables are tiny, so the planner would rightly scan them: forbid the sequential scans to see that the expressions match an index.
        await using (var off = new NpgsqlCommand("SET enable_seqscan = off", connection))
        {
            await off.ExecuteNonQueryAsync();
        }

        await using var command = new NpgsqlCommand("EXPLAIN " + text, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        var plan = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                plan.Add(reader.GetString(0));
            }
        }

        var all = string.Join('\n', plan);
        Assert.True(all.Contains(index, StringComparison.Ordinal) && all.Contains(otherIndex, StringComparison.Ordinal), text + Environment.NewLine + all);
    }
}
